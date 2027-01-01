param([Parameter(Mandatory)][string]$CandidateMsi,[Parameter(Mandatory)][string]$CandidateSetup)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:RUNNER_OS -ne 'Windows'){
 throw 'Quiet update may be tested against installed products only on an ephemeral hosted Windows runner.'
}
$dir=Join-Path $env:RUNNER_TEMP 'rmpcs-quiet-release-fixture'
New-Item -Path $dir -ItemType Directory | Out-Null
$base=Join-Path $dir 'RMPCS-Setup-2.0.9-x64.exe'; $priorMsi=Join-Path $dir 'baseline.msi'
$setup=(Resolve-Path -LiteralPath $CandidateSetup).Path; $candidate=(Resolve-Path -LiteralPath $CandidateMsi).Path
$installRoot=Join-Path $env:ProgramFiles 'Degenerates Inc\RMPCS'; $app=Join-Path $installRoot 'RMPCS.exe'
$desktop=Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory')) "Rusty's PC Toolkit.lnk"
$menu=Join-Path ([Environment]::GetFolderPath('CommonPrograms')) "Degenerate Apps\Rusty's PC Toolkit.lnk"
$optionKey='HKLM:\SOFTWARE\DegeneratesInc\RMPCS\InstallOptions'
$startup='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$runName='RustysPCToolkit'
if((Test-Path -LiteralPath $installRoot) -or (Test-Path -LiteralPath $desktop) -or (Test-Path -LiteralPath $menu) -or (Test-Path -LiteralPath $optionKey)){
 throw 'Runner must start without RMPCS installed.'
}
function Wait-Quiet([string]$File,[string]$Arguments,[int]$Expected,[string]$Phase){
 $p=Start-Process -FilePath $File -ArgumentList $Arguments -WindowStyle Hidden -PassThru
 $cutoff=[DateTime]::UtcNow.AddMinutes(3)
 while(!$p.WaitForExit(100)){
  if([DateTime]::UtcNow -ge $cutoff){ throw "Quiet fixture timed out: $Phase." }
  $p.Refresh()
  if($p.MainWindowHandle -ne 0){throw "Unexpected visible window in quiet fixture: $Phase."}
 }
 if($p.ExitCode -ne $Expected){throw "$Phase returned $($p.ExitCode); expected $Expected"}
 Write-Host "PASS: $Phase ($Expected)"
}
$flag='--quiet-update-only --expected-install-dir "{0}" --expected-installed-version 2.0.9' -f $installRoot
$msiexec=Join-Path $env:WINDIR 'System32\msiexec.exe'
Wait-Quiet $setup $flag 1603 'Wrapper refuses fresh installation'
Wait-Quiet $msiexec ('/i "{0}" /qn /norestart RMPCSQUIETUPDATE=1' -f $candidate) 1603 'MSI transaction independently refuses fresh installation'
if(Test-Path -LiteralPath $installRoot){throw 'Fresh guard created an install.'}

# Trusted exact wrapper bytes were independently verified against the signed v2.0.9 release.
Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/remicks/RMPCS-Windows/releases/download/v2.0.9/RMPCS-Setup-2.0.9-x64.exe' -OutFile $base -MaximumRedirection 5 -TimeoutSec 45
if((Get-FileHash -LiteralPath $base).Hash -ine '347607cf568a875618c4215d4733e43a4deb9eb4cfaef72a0fa1739e7b92a507'){throw 'Baseline wrapper digest changed.'}
$source=[IO.File]::OpenRead($base);$pe=[Reflection.PortableExecutable.PEReader]::new($source)
try{
 $md=[Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
 $block=$pe.GetSectionData($pe.PEHeaders.CorHeader.ResourcesDirectory.RelativeVirtualAddress)
 foreach($entry in $md.ManifestResources){
  $e=$md.GetManifestResource($entry)
  if($md.GetString($e.Name) -cne 'InstallerPayload'){continue}
  $b=$block.GetReader([int]$e.Offset,$block.Length-[int]$e.Offset)
  $n=$b.ReadInt32()
  if($n -le 0 -or $n -gt $b.RemainingBytes){throw 'Invalid baseline MSI resource length'}
  [IO.File]::WriteAllBytes($priorMsi,$b.ReadBytes($n))
 }
}finally{$pe.Dispose();$source.Dispose()}
if((Get-FileHash -LiteralPath $priorMsi).Hash -ine '64196d44ba93d7d75ce2463e80df12638041e265895ba08d0c60335f33a8c4ee'){throw 'Embedded MSI digest changed.'}
Wait-Quiet $msiexec ('/i "{0}" /qn /norestart CREATE_DESKTOP=0 CREATE_STARTMENU=1' -f $priorMsi) 0 'Official v2.0.9 baseline install in ephemeral runner'
if([Diagnostics.FileVersionInfo]::GetVersionInfo($app).FileVersion -ne '2.0.9.0' -or !(Test-Path -LiteralPath $menu) -or (Test-Path -LiteralPath $desktop)){
 throw 'Baseline did not apply expected choices.'
}
if((Get-ItemProperty -LiteralPath $startup -Name $runName -ErrorAction SilentlyContinue)){throw 'Fixture expected no existing RMPCS startup choice.'}
$preferences='HKCU:\Software\DegeneratesInc\RMPCS\Preferences'
foreach($key in $startup,$preferences){if(!(Test-Path -LiteralPath $key)){New-Item -Path $key -Force | Out-Null}}
New-ItemProperty -LiteralPath $startup -Name $runName -Value '"C:\Windows\System32\notepad.exe" /RMPCS-fixture' | Out-Null
New-ItemProperty -LiteralPath $preferences -Name QuietFixture -Value 'Keep saved preference' | Out-Null
$registration=Get-ItemPropertyValue -LiteralPath $startup -Name $runName
$optionBefore=Get-ItemProperty -LiteralPath $optionKey
$inventory=Join-Path $installRoot 'RMPCS.files.txt'; $inventoryBytes=[IO.File]::ReadAllBytes($inventory)
try{[IO.File]::AppendAllText($inventory,'fixture change');Wait-Quiet $setup $flag 1603 'Refuses changed installed runtime'}
finally{[IO.File]::WriteAllBytes($inventory,$inventoryBytes)}
foreach($wrong in '2.0.3','2.0.8','2.0.10'){Wait-Quiet $setup ($flag.Replace('2.0.9',$wrong)) 1603 'Refuses mismatched expected version'}
$cleanup=Join-Path $installRoot 'TaskCleanup.ps1';$cleanupBytes=[IO.File]::ReadAllBytes($cleanup)
if((Get-FileHash -LiteralPath $cleanup).Hash -ine 'eb110ec9868c3782f6f57e1dfc62edb8cf3ef58be5ac5c55b1acfb9d69f26c19'){throw 'Baseline cleanup digest changed.'}
try{[IO.File]::AppendAllText($cleanup,'fixture change');Wait-Quiet $setup $flag 1603 'Refuses changed installed cleanup'}
finally{[IO.File]::WriteAllBytes($cleanup,$cleanupBytes)}
Wait-Quiet $setup $flag 0 'Exact signed v2.0.9 quiet upgrade'
$optionAfter=Get-ItemProperty -LiteralPath $optionKey
if([Diagnostics.FileVersionInfo]::GetVersionInfo($app).FileVersion -ne '2.0.10.0' -or !(Test-Path -LiteralPath $menu) -or (Test-Path -LiteralPath $desktop) -or
 $optionBefore.Desktop -ne $optionAfter.Desktop -or $optionBefore.StartMenu -ne $optionAfter.StartMenu -or
 (Get-ItemPropertyValue -LiteralPath $startup -Name $runName) -cne $registration -or
 (Get-ItemPropertyValue -LiteralPath $preferences -Name QuietFixture) -cne 'Keep saved preference' -or (Get-Process -Name RMPCS -ErrorAction SilentlyContinue)){
 throw 'Quiet upgrade did not preserve options or launched the app.'
}
Wait-Quiet $setup $flag 1603 'Refuses repeating upgrade as same-product repair'
Write-Host 'PASS: quiet signed machine upgrade preserved choices and did not launch RMPCS.'
