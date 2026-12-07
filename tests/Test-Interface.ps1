#Requires -Version 5.1
# Read-only UI checks. Never imports or invokes the provisioning engine.
param([string]$ExecutablePath)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$binary=if($ExecutablePath){[IO.Path]::GetFullPath($ExecutablePath)}else{Join-Path $root 'tinnos-debloat.exe'}
$null=[Reflection.Assembly]::LoadFile($binary)
[Windows.Forms.Application]::EnableVisualStyles()
$work=Join-Path ([IO.Path]::GetTempPath()) ('tinnos-ui-'+[guid]::NewGuid().ToString('N'))
$null=New-Item -Path $work -ItemType Directory
function Assert($condition,$message) {if (!$condition) {throw $message}}
$form=[TinnosDebloat.Ui]::Create()
try {
    $form.ShowInTaskbar=$false; $form.Opacity=0
    $form.StartPosition='Manual'; $form.Location=New-Object Drawing.Point(-32000,-32000)
    $form.Show(); [Windows.Forms.Application]::DoEvents()
    $leftDivider=$form.Controls.Find('workspaceColumns',$true)[0]
    $rightDivider=$form.Controls.Find('workspaceDivider',$true)[0]
    $initialLeft=$leftDivider.SplitterDistance;$initialRight=$rightDivider.SplitterDistance
    $leftDivider.SplitterDistance=$initialLeft+25;[Windows.Forms.Application]::DoEvents()
    Assert ($leftDivider.SplitterDistance -eq $initialLeft+25) 'Sidebar divider cannot resize.'
    $rightDivider.SplitterDistance=$initialRight-25;[Windows.Forms.Application]::DoEvents()
    Assert ($rightDivider.SplitterDistance -eq $initialRight-25) 'Workspace divider cannot resize.'
    $leftDivider.SplitterDistance=$initialLeft;$rightDivider.SplitterDistance=$initialRight
    $pageNames=@('Pickups','No More Wasps','Camera Mode')
    foreach ($page in 0..2) {
        Assert ($form.Controls.Find(('navPage'+$page),$true)[0].Text -eq $pageNames[$page]) 'Action-based page reference missing.' 
        $form.Controls.Find(('navPage'+$page),$true)[0].PerformClick()
        [Windows.Forms.Application]::DoEvents()
        Assert $form.Controls.Find('desktopPreview',$true)[0].Visible 'Preview disappears on navigation.'
        Assert $form.Controls.Find('systemOverview',$true)[0].Visible 'System overview disappears on navigation.'
    }
    $form.Controls.Find('navPage0',$true)[0].PerformClick();[Windows.Forms.Application]::DoEvents()
    Assert ($form.Controls.Find('installerWorkspace',$true).Count -eq 1) 'Unified installer workspace missing.'
    Assert ($form.Controls.Find('detailTabs',$true)[0].Visible) 'Logs are not permanently visible.'
    Assert ($form.Controls.Find('detailsButton',$true).Count -eq 0) 'Logs toggle remains.'
    Assert ($form.Controls.Find('navPage3',$true).Count -eq 0) 'Overview remains in navigation.'
    Assert ($form.Controls.Find('deviceType',$true).Count -eq 0 -and $form.Controls.Find('manufacturer',$true).Count -eq 0) 'Manual hardware selectors remain.'
    Assert ($form.Controls.Find('brandTitle',$true).Count -eq 0) 'Product name remains in the header.'
    Assert ($form.Controls.Find('brandEmblem',$true).Count -eq 0) 'Sidebar logo remains.'
    Assert ($form.Controls.Find('installList',$true)[0].Items.Count -eq 4) 'Wallpaper still mixed with app choices.'
    $first=Join-Path $work 'first app.exe'; $second=Join-Path $work 'second app.msi'
    [IO.File]::WriteAllText($first,'UI fixture, never execute')
    [IO.File]::WriteAllText($second,'UI fixture, never execute')
    $form.AddLocalInstallers([string[]]@($first,$second,$first))
    $selection=$form.SelectedConfiguration() | ConvertFrom-Json
    Assert ($selection.LocalInstallers.Count -eq 2) 'Multiple installers or duplicate handling failed.'
    Assert ($selection.LocalInstallers[0] -eq $first -and $selection.LocalInstallers[1] -eq $second) 'Installer order/path changed.'
    Assert (!$selection.PinInstalledApps) 'Taskbar pinning must be opt-in.'
    $preview=$form.Controls.Find('desktopPreview',$true)[0]
    Assert $preview.EmptyTaskbar 'Default preview must show no pinned apps.'
    $pin=$form.GetType().GetField('pinApps',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)
    $pin.Checked=$true
    Assert (!$preview.EmptyTaskbar -and 'EmptyTaskbar' -notin (($form.SelectedConfiguration() | ConvertFrom-Json).RemoveItems)) 'Pinning must deselect taskbar clearing.'
    $form.SetCleanupChecked('EmptyTaskbar',$true)
    Assert (!$pin.Checked -and $preview.EmptyTaskbar) 'Taskbar clearing must disable pinning and refresh the preview.'
    $form.SelectAllGear($false); $form.SelectAllCleanup($false)
    $apps=$form.Controls.Find('installList',$true)[0]
    Assert ($apps.Items.Count -eq 6) 'Local installers were not added to the main list.'
    Assert ((($form.SelectedConfiguration() | ConvertFrom-Json).LocalInstallers).Count -eq 2) 'Clear all unchecked fixed local installers.'
    $apps.SetItemChecked(4,$false);$apps.SetItemChecked(5,$false)
    Assert ($apps.GetItemChecked(4) -and $apps.GetItemChecked(5)) 'Queued installers must remain checked when unchecking is attempted.'
    $selection=$form.SelectedConfiguration() | ConvertFrom-Json
    Assert ($selection.InstallItems.Count -eq 0 -and $selection.RemoveItems.Count -eq 0 -and $selection.LocalInstallers.Count -eq 2) 'Page selections lost or leaked.'
    $preview=$form.Controls.Find('desktopPreview',$true)[0]
    Assert ($preview.Programs.Count -eq 2) 'Local installers missing from preview.'
    $bitmap=New-Object Drawing.Bitmap(12,12)
    $image=Join-Path $work 'wallpaper.png'
    try {$bitmap.Save($image,[Drawing.Imaging.ImageFormat]::Png)} finally {$bitmap.Dispose()}
    $apps.SetItemChecked(4,$false)
    Assert $apps.GetItemChecked(4) 'Custom installer could be unchecked.'
    Assert ($form.Controls.Find('groupManufacturer',$true).Count -eq 0) 'Manufacturer section remains.'
    Assert ($form.Controls.Find('startButton',$true)[0].Text -in @('START DEBLOAT','Detecting hardware...')) 'Run label missing.'
    $form.SetImageSelections($image,$image)
    $selection=$form.SelectedConfiguration() | ConvertFrom-Json
    Assert ($selection.WallpaperPath -eq $image -and $selection.LockScreenPath -eq $image) 'Separate image selection failed.'
    $form.Controls.Find('navPage2',$true)[0].PerformClick();[Windows.Forms.Application]::DoEvents()
    Assert ($form.Controls.Find('wallpaperPreview',$true)[0].WallpaperPath -eq $image -and $form.Controls.Find('lockScreenPreview',$true)[0].WallpaperPath -eq $image) 'Image previews stale.'
    Assert ($form.Controls.Find('wallpaperPreview',$true)[0].ImageOnly -and $form.Controls.Find('lockScreenPreview',$true)[0].ImageOnly) 'Image previews include desktop chrome.'
    $form.Controls.Find('wallpaperCheck',$true)[0].Checked=$false
    $remaining=$form.SelectedConfiguration() | ConvertFrom-Json
    Assert (!$remaining.PSObject.Properties['WallpaperPath'] -and $remaining.LockScreenPath -eq $image) 'Removing wallpaper also removed lock screen.'
    $form.Controls.Find('removeLockScreen',$true)[0].PerformClick()
    Assert (!(($form.SelectedConfiguration() | ConvertFrom-Json).PSObject.Properties['LockScreenPath'])) 'Lock screen remove button failed.'
    $form.SetImageSelections('','')
    Assert ($preview.WallpaperPath -eq '') 'Cleared image remains in preview.'
    $form.Controls.Find('navPage0',$true)[0].PerformClick();[Windows.Forms.Application]::DoEvents()
    $apps.TopIndex=4;$apps.Invalidate();[Windows.Forms.Application]::DoEvents()
    $removeButtons=@($apps.Controls | Where-Object {$_ -is [Windows.Forms.Button] -and $_.AccessibleName -like 'Remove *'})
    Assert ($removeButtons.Count -eq 2) 'Local installer remove buttons missing.'
    foreach ($button in @($removeButtons)+@($form.Controls.Find('removeWallpaper',$true)[0],$form.Controls.Find('removeLockScreen',$true)[0])) {
        Assert ($button.FlatStyle -eq 'Flat' -and $button.FlatAppearance.BorderSize -eq 0) 'Remove action must be a borderless X.'
    }
    $removeButtons[0].PerformClick();[Windows.Forms.Application]::DoEvents()
    Assert ($apps.Items.Count -eq 5 -and (($form.SelectedConfiguration() | ConvertFrom-Json).LocalInstallers).Count -eq 1) 'Row remove button did not remove the installer.'
    Assert ($form.Controls.Find('addInstallerButton',$true)[0].Text -eq '+  Add installer') 'Add installer button missing.'
    $form.RemoveLocalInstaller($first);$form.RemoveLocalInstaller($second)
    $reg=Join-Path $work 'set_gcpw_token.reg'
    [IO.File]::WriteAllText($reg,"Windows Registry Editor Version 5.00`r`n[HKEY_LOCAL_MACHINE\SOFTWARE\Google\GCPW]`r`n")
    $form.AddLocalInstallers([string[]]@($reg))
    $registryConfig=$form.SelectedConfiguration() | ConvertFrom-Json
    Assert ($registryConfig.LocalInstallers.Count -eq 1 -and $registryConfig.LocalInstallers[0] -eq $reg) 'Registry file was not queued as installer.'
    Assert (!$registryConfig.PinInstalledApps) 'Registry-only queue requested taskbar pinning.'
    $cancelled=[TinnosDebloat.Ui]::Create((New-Object TinnosDebloat.HardwareIdentity('Unknown',$false)))
    try {
        $confirmation=[pscustomobject]@{Calls=0}
        $cancelled.ConfirmRun=[Func[bool]]({$confirmation.Calls++;return $false}.GetNewClosure())
        $cancelled.ShowInTaskbar=$false;$cancelled.Opacity=0;$cancelled.Show()
        $cancelled.Controls.Find('startButton',$true)[0].PerformClick()
        Assert ($confirmation.Calls -eq 1) 'Run confirmation missing.'
        Assert ($cancelled.Controls.Find('startButton',$true)[0].Enabled) 'Cancelled confirmation started work.'
    } finally {$cancelled.Close();$cancelled.Dispose()}
    foreach ($case in @(@('Dell Inc.', $false, 'DellSupportAssist', 'MyASUS'), @('ASUSTeK COMPUTER INC.', $true, 'MyASUS', 'DellSupportAssist'), @('Unknown', $false, '', 'DellSupportAssist'))) {
        $identity=New-Object TinnosDebloat.HardwareIdentity($case[0],$case[1])
        $scoped=[TinnosDebloat.Ui]::Create($identity)
        try {
            $scoped.SelectAllCleanup($true)
            $config=$scoped.SelectedConfiguration() | ConvertFrom-Json
            if ($case[2]) {Assert ($case[2] -in $config.RemoveItems) 'Detected OEM options missing.'}
            Assert ($case[3] -notin $config.RemoveItems) 'Another vendor cleanup leaked.'
            if (!$case[2]) {Assert ('MyASUS' -notin $config.RemoveItems) 'Unknown hardware enabled OEM cleanup.'}
        } finally {$scoped.Dispose()}
    }
    Write-Output 'PASS all three pages retain preview, multi-file queue, exact config, sidebar branding and independent wallpaper selection.'
} finally {$form.Close();$form.Dispose()}
# Keep tiny fixtures in the OS temp directory; never execute installers or deployment.
