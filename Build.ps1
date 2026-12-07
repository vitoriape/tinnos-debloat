#Requires -Version 5.1
[CmdletBinding()]
param([string]$OutputPath)
$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Windows .NET Framework 4.x compiler is required.' }
$output=if ($OutputPath) {[IO.Path]::GetFullPath($OutputPath)} else {Join-Path $PSScriptRoot 'tinnos-debloat.exe'}
$arguments=@('/nologo','/target:winexe','/platform:x64','/optimize+',
    '/reference:System.Management.dll','/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll','/reference:System.Web.Extensions.dll',
    "/win32manifest:$PSScriptRoot\src\app.manifest", "/out:$output")
foreach ($name in @('Invoke-Provisioning.ps1','Invoke-UserCleanup.ps1','Provisioning.psm1','Check-OfficeActivation.ps1','config.example.json','error-codes.json','debloat-catalog.json')) {
    $arguments += "/resource:$PSScriptRoot\$name,Payload.$name"
}
$arguments += "/win32icon:$PSScriptRoot\assets\app.ico"
$arguments += "/resource:$PSScriptRoot\assets\app.ico,Brand.app.ico"
$arguments += "/resource:$PSScriptRoot\assets\emblem.png,Brand.emblem.png"
foreach ($logo in @('Chrome','Drive')) {$arguments += "/resource:$PSScriptRoot\assets\$logo.png,Brand.$logo.png"}
$arguments += "$PSScriptRoot\src\Program.cs"
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw "C# compilation failed: $LASTEXITCODE" }
$hash=(Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash
"$hash  $([IO.Path]::GetFileName($output))" | Set-Content -LiteralPath "$output.sha256" -Encoding ASCII
[pscustomobject]@{Executable=$output;Bytes=(Get-Item -LiteralPath $output).Length;SHA256=$hash}
