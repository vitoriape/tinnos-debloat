#Requires -Version 5.1
# Draw the real form to an image without showing it or invoking run handlers.
param([string]$ExecutablePath, [switch]$Details, [switch]$SampleInstallers, [ValidateRange(0,2)][int]$Page = 0)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$binary=if($ExecutablePath){[IO.Path]::GetFullPath($ExecutablePath)}else{Join-Path $root 'tinnos-debloat.exe'}
$null=[Reflection.Assembly]::LoadFile($binary)
[Windows.Forms.Application]::EnableVisualStyles()
$form=[TinnosDebloat.Ui]::Create()
$bitmap=$null
try {
    # Invisible/off-screen showing lets WinForms perform its normal child layout.
    $form.ShowInTaskbar=$false; $form.Opacity=0
    $form.StartPosition=[Windows.Forms.FormStartPosition]::Manual
    $form.Location=New-Object Drawing.Point(-32000,-32000)
    $form.Show(); [Windows.Forms.Application]::DoEvents(); $form.PerformLayout()
    if ($SampleInstallers) {
        $fixtures=Join-Path ([IO.Path]::GetTempPath()) ('installer-preview-'+[guid]::NewGuid().ToString('N'))
        $null=New-Item -Path $fixtures -ItemType Directory
        $samplePaths=[string[]]@((Join-Path $fixtures 'Example application.exe'),(Join-Path $fixtures 'Example package.msi'))
        foreach ($sample in $samplePaths) {[IO.File]::WriteAllText($sample,'Preview fixture. Never execute.')}
        $form.AddLocalInstallers($samplePaths)
    }
    $form.Controls.Find(("navPage"+$Page),$true)[0].PerformClick()
    if ($Details) {
        # Illustrative events only: never start provisioning on the developer's PC.
        $form.ApplyEvent('{"Kind":"Success","Task":"Chrome (example)","Message":"Installed and verified"}')
        $form.ApplyEvent('{"Kind":"Progress","Task":"Google Drive (example)","Message":"Installer running. Elapsed: 00:30. Remaining time: unavailable."}')

    }
    [Windows.Forms.Application]::DoEvents(); $form.PerformLayout()
    # Capture real telemetry after the first timer interval, without provisioning.
    $sampleWait=[Diagnostics.Stopwatch]::StartNew()
    while ($sampleWait.ElapsedMilliseconds -lt 3300) {[Windows.Forms.Application]::DoEvents(); [Threading.Thread]::Sleep(30)}
    $bitmap=New-Object Drawing.Bitmap($form.Width,$form.Height)
    $form.DrawToBitmap($bitmap,(New-Object Drawing.Rectangle(0,0,$form.Width,$form.Height)))
    $docs=Join-Path $root 'assets'; $null=New-Item -Path $docs -ItemType Directory -Force
    $file=if ($SampleInstallers) {'interface-installers.png'} elseif ($Details) {'interface-details.png'} elseif ($Page -gt 0) {'interface-page-'+$Page+'.png'} else {'interface.png'}
    $bitmap.Save((Join-Path $docs $file),[Drawing.Imaging.ImageFormat]::Png)
    Write-Output 'Interface preview rendered without deployment.'
} finally {if ($null -ne $bitmap) {$bitmap.Dispose()}; $form.Dispose()}
