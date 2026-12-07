# Dot-sourced by Run-Tests.ps1. Files are fixtures; registry/install/startup calls are mocked.
Test 'Gold palette and dark Office/Windows preferences cover the actual selected color and both Windows themes' {
    $gold=@(Get-DesktopPreferenceValues AccentGold)
    $palette=($gold | Where-Object Name -eq AccentPalette).Value
    Assert ($palette.Length -eq 64 -and $palette.Substring(24,6) -eq 'FFB900') 'Selected Windows accent palette slot is not yellow gold.'
    Assert (($gold | Where-Object Name -eq AutoColorization).Value -eq 0) 'Automatic accent would override gold.'
    $dark=@(Get-DesktopPreferenceValues DarkMode)
    Assert (($dark | Where-Object Name -eq AppsUseLightTheme).Value -eq 0) 'Apps are not dark.'
    Assert (($dark | Where-Object Name -eq SystemUsesLightTheme).Value -eq 0) 'Windows UI is not dark.'
    Assert (($dark | Where-Object Name -eq 'UI Theme').Value -eq 4) 'Office black theme missing.'
    $empty=@(Get-DesktopPreferenceValues EmptyTaskbar)
    foreach ($name in @('SearchboxTaskbarMode','ShowTaskViewButton','TaskbarDa','TaskbarMn','ShowCopilotButton')) {Assert (($empty | Where-Object Name -eq $name).Value -eq 0) ('Taskbar item still enabled: '+$name)}
}
Test 'Conflicting empty-taskbar and pin-app selections fail before mutation' {
    $path=Join-Path $work 'taskbar-conflict.json'
    @{InstallItems=@();RemoveItems=@('EmptyTaskbar');PinInstalledApps=$true}|ConvertTo-Json|Set-Content -LiteralPath $path
    Throws {Read-DeploymentConfig $path}
}
Test 'Empty taskbar preserves managed layouts and replaces only layouts owned by this application (mocked)' {
    $module=Get-Module Provisioning
    try {
        & $module {
            function script:Test-Path {$true}
            function script:Get-ItemProperty {[pscustomobject]@{StartLayoutFile='C:\Organization\managed.xml'}}
        }
        Throws {Assert-TaskbarPolicy 'Registry::HKEY_USERS\fixture'}
    } finally {Reset-Engine}
}
Test 'TranslucentTB Appx archive identities are checked before installation' {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $folder=Join-Path $work 'appx-identity';$null=New-Item -Path $folder -ItemType Directory
    [IO.File]::WriteAllText((Join-Path $folder 'AppxManifest.xml'),'<Package><Identity Name="Microsoft.UI.Xaml.2.8" Publisher="Microsoft fixture" /></Package>')
    $package=Join-Path $work 'identity-fixture.appx'
    [IO.Compression.ZipFile]::CreateFromDirectory($folder,$package)
    Assert-AppxMediaIdentity $package 'Microsoft.UI.Xaml.2.8' 'Microsoft fixture'
    Throws {Assert-AppxMediaIdentity $package 'Wrong.App' 'Microsoft fixture'}
    Throws {Assert-AppxMediaIdentity $package 'Microsoft.UI.Xaml.2.8' 'Untrusted publisher'}
}
Test 'Taskbar pins are backed up before only pin shortcuts and values are removed (mocked registry)' {
    $module=Get-Module Provisioning
    $profile=[pscustomobject]@{LocalPath=(Join-Path $work 'pin-profile');SID='fixture'}
    $pins=Join-Path $profile.LocalPath 'AppData\Roaming\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar'
    $null=New-Item -Path $pins -ItemType Directory -Force
    [IO.File]::WriteAllText((Join-Path $pins 'Fixture.lnk'),'shortcut fixture, never launched')
    [IO.File]::WriteAllText((Join-Path $pins 'Keep.txt'),'not a pin')
    try {
        & $module {
            $script:PinValues=@{Favorites=[byte[]]@(1,2,3);FavoritesResolve=[byte[]]@(4,5)};$script:PinPolicy=@{}
            function script:Test-Path {param($LiteralPath);if ($LiteralPath -like 'Registry::*') {return $true};Microsoft.PowerShell.Management\Test-Path -LiteralPath $LiteralPath}
            function script:Get-ItemProperty {param($LiteralPath);if ($LiteralPath -like '*\Taskband') {[pscustomobject]$script:PinValues} else {[pscustomobject]$script:PinPolicy}}
            function script:New-Item {param($Path,$ItemType,[switch]$Force);if ($Path -notlike 'Registry::*') {Microsoft.PowerShell.Management\New-Item -Path $Path -ItemType $ItemType -Force}}
            function script:New-ItemProperty {param($LiteralPath,$Name,$Value);$script:PinPolicy[$Name]=$Value}
            function script:Remove-ItemProperty {param($LiteralPath,$Name);$script:PinValues.Remove($Name)}
            function script:Set-VerifiedDword {param($Path,$Name,$Value);$script:PinPolicy[$Name]=$Value}
        }
        $result=Clear-ProfileTaskbar 'Registry::HKEY_USERS\fixture' $profile
        Assert (Test-Path -LiteralPath (Join-Path $result.Backup 'Fixture.lnk')) 'Shortcut backup missing.'
        Assert (Test-Path -LiteralPath (Join-Path $result.Backup 'taskband.clixml')) 'Registry-value backup missing.'
        Assert (!(Test-Path -LiteralPath (Join-Path $pins 'Fixture.lnk'))) 'Pin shortcut remains.'
        Assert (Test-Path -LiteralPath (Join-Path $pins 'Keep.txt')) 'Unrelated file was removed.'
        Assert (Test-ProfileTaskbarEmpty 'Registry::HKEY_USERS\fixture' $profile) 'Empty layout/pin verification failed.'
    } finally {Reset-Engine}
}
