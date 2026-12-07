# Dot-sourced by Run-Tests.ps1; all execution paths below are mocked.
Test 'Local queue validates extensions, preserves order and rejects unrelated registry keys' {
    $first=Join-Path $work 'local one.exe'; $second=Join-Path $work 'local two.msi'
    [IO.File]::WriteAllText($first,'fixture'); [IO.File]::WriteAllText($second,'fixture')
    $path=Join-Path $work 'local-config.json'
    @{InstallItems=@();RemoveItems=@();LocalInstallers=@($first,$second);PinInstalledApps=$true} | ConvertTo-Json | Set-Content $path
    $selection=Read-DeploymentConfig $path
    Assert ($selection.LocalInstallers.Count -eq 2 -and $selection.LocalInstallers[0] -eq $first -and $selection.LocalInstallers[1] -eq $second) 'Local queue changed.'
    Throws {Assert-LocalInstaller (Join-Path $work 'missing.exe')}
    $invalid=Join-Path $work 'not-an-installer.txt'; [IO.File]::WriteAllText($invalid,'fixture')
    Throws {Assert-LocalInstaller $invalid}
    $reg=Join-Path $work 'set_gcpw_token.reg'
    [IO.File]::WriteAllText($reg,"Windows Registry Editor Version 5.00`r`n[HKEY_LOCAL_MACHINE\SOFTWARE\Google\GCPW]`r`n"+'"enrollment_token"="fixture"')
    Assert-GcpwRegistryFile $reg
    [IO.File]::WriteAllText($reg,"Windows Registry Editor Version 5.00`r`n[HKEY_LOCAL_MACHINE\SOFTWARE\Unrelated]`r`n")
    Throws {Assert-GcpwRegistryFile $reg}
}
Test 'Local installer dispatch uses visible EXE, MSI no-restart, and package installation (mocked)' {
    $module=Get-Module Provisioning
    try {
        & $module {
            $script:Dispatch=@()
            function script:Assert-LocalInstaller {}
            function script:Get-ChildItem { @() }
            function script:Invoke-Installer($FilePath,$Arguments,[switch]$Interactive) {
                $script:Dispatch+= [pscustomobject]@{File=$FilePath;Arguments=$Arguments;Interactive=[bool]$Interactive};return 0
            }
            function script:Add-AppxPackage($Path) {$script:Dispatch+=[pscustomobject]@{File=$Path;Arguments='Package';Interactive=$false}}
        }
        $exeResult=Install-LocalApplication 'C:\fixtures\one.exe'
        $null=Install-LocalApplication 'C:\fixtures\two.msi'
        $null=Install-LocalApplication 'C:\fixtures\three.msix'
        $calls=@(& $module {$script:Dispatch})
        Assert ($calls.Count -eq 3 -and $calls[0].Interactive -and $calls[0].Arguments -eq '') 'EXE execution changed.'
        Assert ($calls[1].Arguments -match '/passive /norestart' -and $calls[2].Arguments -eq 'Package') 'Installer dispatch wrong.'
        Assert ($exeResult.Status -eq 'Configured') 'Unverified product claimed installed.'
    } finally {Reset-Engine}
}
Test 'New preference actions are opt-in and Smart App Control remains a manual pending action' {
    $catalog=Get-Content (Join-Path $root 'debloat-catalog.json') -Raw | ConvertFrom-Json
    foreach ($id in @('BestPerformance','DynamicLighting','QuietStartup')) {
        Assert (!(($catalog | Where-Object Id -eq $id).DefaultSelected)) ('Automatic opt-in: '+$id)
    }
    $effects=@(Get-DesktopPreferenceValues BestPerformance)
    Assert (($effects | Where-Object Name -eq VisualFXSetting).Value -eq 2) 'Best performance not selected.'
    Assert (($effects | Where-Object Name -eq UserPreferencesMask).Type -eq 'Binary') 'Effect mask missing.'
    $lighting=@(Get-DesktopPreferenceValues DynamicLighting)
    Assert (($lighting | Where-Object Name -eq AmbientLightingEnabled).Value -eq 0) 'Dynamic Lighting not off.'
    Assert ((Set-SelectedDesktopSetting SmartAppControl).Status -eq 'Pending') 'Manual security action claimed complete.'
}
