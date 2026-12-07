#Requires -Version 5.1
# Read-only UI regression checks. No engine import, deployment or settings changes.
param([string]$ExecutablePath)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$binary=if ($ExecutablePath) {[IO.Path]::GetFullPath($ExecutablePath)} else {Join-Path (Split-Path $PSScriptRoot -Parent) 'tinnos-debloat.exe'}
$null=[Reflection.Assembly]::LoadFile($binary)
foreach ($case in @(
    @{Status='Complete';Code=0;Reboot=$false;Expected='successfully';Icon='Information'},
    @{Status='Pending';Code=3010;Reboot=$true;Expected='pending';Icon='Warning'},
    @{Status='CompletedWithIssues';Code=2;Reboot=$false;Expected='errors';Icon='Warning'},
    @{Status='Failed';Code=1;Reboot=$false;Expected='errors';Icon='Warning'},
    @{Status='Complete';Code=1;Reboot=$false;Expected='errors';Icon='Warning'},
    @{Status='';Code=0;Reboot=$false;Expected='valid final report';Icon='Warning'}
)) {
    $form=[TinnosDebloat.Ui]::Create((New-Object TinnosDebloat.HardwareIdentity('Unknown',$false)))
    $evidence=@{Calls=0;Message='';Icon=''}
    try {
        $form.NotifyCompletion=[Action[string,Windows.Forms.MessageBoxIcon]]({param($message,$icon);$evidence.Calls++;$evidence.Message=$message;$evidence.Icon=[string]$icon}.GetNewClosure())
        if ($case.Status) {$form.ApplyResult((@{Status=$case.Status;RebootRequired=$case.Reboot}|ConvertTo-Json -Compress))}
        $form.CompleteRun($case.Code);$form.CompleteRun($case.Code)
        if ($evidence.Calls -ne 1 -or $evidence.Message -notmatch $case.Expected -or [int][Windows.Forms.MessageBoxIcon]$evidence.Icon -ne [int][Windows.Forms.MessageBoxIcon]$case.Icon) {throw ('Completion notification mismatch: status='+$case.Status+' calls='+$evidence.Calls+' icon='+$evidence.Icon+' message='+$evidence.Message)}
        if ($case.Reboot -and $evidence.Message -notmatch 'sign out') {throw 'Restart/sign-in instructions missing.'}
        if ($form.Controls.Find('liveLog',$true)[0].Text -notmatch $case.Expected) {throw 'Completion message not retained in the log.'}
    } finally {$form.Dispose()}
}
Write-Output 'PASS completion summaries: success, pending, failures, missing report and single notification (no deployment).'
