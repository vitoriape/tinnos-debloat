#Requires -Version 5.1
# Tests compiled baseline persistence in a temporary directory; no provisioning.
param([string]$ExecutablePath)
$ErrorActionPreference='Stop'
$binary=if($ExecutablePath){[IO.Path]::GetFullPath($ExecutablePath)}else{Join-Path (Split-Path $PSScriptRoot -Parent) 'tinnos-debloat.exe'}
$null=[Reflection.Assembly]::LoadFile($binary)
$folder=Join-Path ([IO.Path]::GetTempPath()) ('tinnos-baseline-'+[guid]::NewGuid().ToString('N'))
$null=New-Item -Path $folder -ItemType Directory
function Assert($condition,$message){if(!$condition){throw $message}}
try {
    $path=Join-Path $folder 'baseline.json'
    Assert ($null -eq [TinnosDebloat.BaselineStore]::Load($path)) 'Missing baseline must await the first measurement.'
    $first=[TinnosDebloat.BaselineStore]::Capture($path,23.5,48.25)
    $original=[IO.File]::ReadAllText($path)
    $later=[TinnosDebloat.BaselineStore]::Capture($path,80,90)
    Assert ($later.CpuPercent -eq 23.5 -and $later.RamPercent -eq 48.25 -and $later.CapturedUtc -eq $first.CapturedUtc) 'A later run replaced the first baseline.'
    Assert ([IO.File]::ReadAllText($path) -ceq $original) 'Existing baseline bytes were changed.'
    $loaded=[TinnosDebloat.BaselineStore]::Load($path)
    Assert ($loaded.Computer -eq $env:COMPUTERNAME -and $loaded.Version -eq 1) 'Machine identity/schema missing.'
    Add-Type -AssemblyName System.Windows.Forms,System.Drawing
    $formType=[TinnosDebloat.Ui].Assembly.GetType('TinnosDebloat.MainForm')
    foreach($launch in 1..2) {
        $constructor=$formType.GetConstructor([type[]]@([TinnosDebloat.HardwareIdentity],[string]))
        $identity=New-Object TinnosDebloat.HardwareIdentity('Unknown',$false)
        $form=$constructor.Invoke([object[]]@($identity.PSObject.BaseObject,[string]$path))
        try {
            $form.ShowInTaskbar=$false;$form.Opacity=0;$form.Location=New-Object Drawing.Point(-32000,-32000);$form.Show()
            $flags=[Reflection.BindingFlags]'Instance,NonPublic'
            $formType.GetMethod('RefreshMetrics',$flags).Invoke($form,@())
            Assert ($formType.GetField('beforeCpu',$flags).GetValue($form) -eq 23.5 -and $formType.GetField('beforeRamPercent',$flags).GetValue($form) -eq 48.25) 'Reopened UI did not retain the original BEFORE measurement.'
            Assert ([IO.File]::ReadAllText($path) -ceq $original) 'Live telemetry changed the saved baseline.'
        } finally {$form.Close();$form.Dispose()}
    }
    foreach($invalid in @('{broken','{}',($original -replace '"CpuPercent":23.5','"CpuPercent":101'),($original -replace '"Computer":"[^"]+"','"Computer":"OTHER-COMPUTER"'))) {
        [IO.File]::WriteAllText($path,$invalid)
        $rejected=$false
        try{$null=[TinnosDebloat.BaselineStore]::Capture($path,10,20)}catch{$rejected=$true}
        Assert $rejected 'Invalid or foreign baseline must be rejected.'
        Assert ([IO.File]::ReadAllText($path) -ceq $invalid) 'Invalid baseline was silently overwritten.'
    }
    $badPath=Join-Path $folder 'invalid-sample.json'
    $rejected=$false
    try{$null=[TinnosDebloat.BaselineStore]::Capture($badPath,[double]::NaN,25)}catch{$rejected=$true}
    Assert ($rejected -and !(Test-Path -LiteralPath $badPath)) 'Unavailable CPU must not be saved as a measurement.'
    Write-Output 'PASS baseline persistence: first measurement retained, reload, invalid samples/files and machine identity (temporary files only).'
} finally {
    $target=[IO.Path]::GetFullPath($folder)
    if([IO.Path]::GetDirectoryName($target) -ne [IO.Path]::GetTempPath().TrimEnd('\') -or [IO.Path]::GetFileName($target) -notmatch '^tinnos-baseline-[0-9a-f]{32}$'){throw 'Unexpected test cleanup path.'}
    Remove-Item -LiteralPath $target -Recurse -Force
}
