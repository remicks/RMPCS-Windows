param([Parameter(Mandatory)][string]$Baseline, [Parameter(Mandatory)][string]$Candidate, [Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:RUNNER_OS -ne 'Windows') {
    throw 'Run this destructive MSI fixture only on an ephemeral GitHub-hosted Windows runner.'
}
$baselineMsi = Join-Path $env:RUNNER_TEMP 'RMPCS-1.0.17-fixture.msi'
$baselineApp = Join-Path $env:RUNNER_TEMP 'RMPCS-1.0.17-fixture'
dotnet publish (Join-Path $Baseline 'RMPCS.App/RMPCS.App.csproj') -c Release -r win-x64 --self-contained true -o $baselineApp
if ($LASTEXITCODE) { throw 'Baseline application build failed.' }
dotnet run --project (Join-Path $Baseline 'RMPCS.Packaging/RMPCS.Packaging.csproj') -c Release -- $baselineApp (Join-Path $Baseline 'Installer/TaskCleanup.ps1') $baselineMsi
if ($LASTEXITCODE) { throw 'Baseline MSI build failed.' }

function Install-Msi([string]$Path, [string]$Phase, [string]$Choices = '') {
    $log = Join-Path $env:RUNNER_TEMP ('RMPCS-upgrade-' + $Phase + '.log')
    $run = Start-Process -FilePath (Join-Path $env:SystemRoot 'System32/msiexec.exe') -ArgumentList ('/i "{0}" /qn /norestart /l*v "{1}" {2}' -f $Path,$log,$Choices) -PassThru -WindowStyle Hidden
    if (-not $run.WaitForExit(120000)) { throw "$Phase MSI timed out" }
    if ($run.ExitCode -ne 0) {
        Get-Content -LiteralPath $log -Tail 80 | Write-Host
        throw "$Phase MSI returned $($run.ExitCode)"
    }
}

$programs = [Environment]::GetFolderPath('CommonPrograms')
$exe = Join-Path $env:ProgramFiles 'Degenerates Inc/RMPCS/RMPCS.exe'
$oldLink = Join-Path $programs "RMPCS/Rusty's PC Toolkit.lnk"
$newFolder = Join-Path $programs 'Degenerate Apps'
$newLink = Join-Path $newFolder "Rusty's PC Toolkit.lnk"
$desktop = Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory')) "Rusty's PC Toolkit.lnk"
$preferences = 'HKCU:\Software\DegeneratesInc\RMPCS\Preferences'
$installOptions = 'HKLM:\SOFTWARE\DegeneratesInc\RMPCS\InstallOptions'
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$data = Join-Path $env:ProgramData "RMPCS/Users/$sid/Logs"
foreach ($path in @($exe,$oldLink,$newFolder,$desktop,$preferences,$installOptions,(Join-Path $env:ProgramData 'RMPCS'))) {
    if (Test-Path -LiteralPath $path) { throw "Fixture expected a clean Windows runner: $path" }
}
Install-Msi $baselineMsi 'baseline' 'CREATE_STARTMENU=1 CREATE_DESKTOP=0'
if (!(Test-Path -LiteralPath $oldLink) -or (Test-Path -LiteralPath $desktop)) { throw 'Baseline did not match expected shortcut choices.' }
New-Item -ItemType Directory -Path $newFolder,$data -Force | Out-Null
New-Item -Path $preferences -Force | Out-Null
$marker = [guid]::NewGuid().ToString()
New-ItemProperty -Path $preferences -Name 'UpgradeFixture' -Value $marker -PropertyType String | Out-Null
$shell = New-Object -ComObject WScript.Shell
$peer = Join-Path $newFolder 'Parallel App Fixture.lnk'
$peerLink = $shell.CreateShortcut($peer)
$peerLink.TargetPath = Join-Path $env:SystemRoot 'System32/notepad.exe'
$peerLink.Save()
$peerHash = (Get-FileHash -LiteralPath $peer).Hash
$record = Join-Path $data 'upgrade-fixture.log'
Set-Content -LiteralPath $record -Value $marker -Encoding utf8
$recordHash = (Get-FileHash -LiteralPath $record).Hash

Install-Msi (Resolve-Path -LiteralPath $Candidate).Path 'upgrade'
if ((Test-Path -LiteralPath $oldLink) -or !(Test-Path -LiteralPath $newLink) -or (Test-Path -LiteralPath $desktop)) { throw 'Upgrade did not preserve shortcut choices and migrate the owned link.' }
$link = $shell.CreateShortcut($newLink)
if ($link.TargetPath -ne $exe -or ![string]::IsNullOrEmpty($link.Arguments)) { throw 'New shortcut has an unexpected target or arguments.' }
if ([Diagnostics.FileVersionInfo]::GetVersionInfo($exe).FileVersion -ne "$Version.0") { throw 'Installed executable was not updated in place.' }
if ((Get-FileHash -LiteralPath $peer).Hash -ne $peerHash -or (Get-FileHash -LiteralPath $record).Hash -ne $recordHash -or (Get-ItemPropertyValue -LiteralPath $preferences -Name UpgradeFixture) -ne $marker) { throw 'Upgrade modified peer shortcut, settings or maintenance data fixture.' }
Write-Host 'RMPCS old-to-new MSI upgrade preserved the protected app path, shortcut option, shared-folder peer, sample preference and sample local data.'
