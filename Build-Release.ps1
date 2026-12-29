param([switch]$DesktopChecks)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$version=([xml](Get-Content RMPCS.App\RMPCS.App.csproj -Raw)).Project.PropertyGroup.Version
$release=Join-Path $PSScriptRoot ('artifacts\v'+$version)
$app=Join-Path $release 'App'
New-Item -ItemType Directory -Force -Path $release | Out-Null
function Run-Dotnet([string[]]$Arguments) { & dotnet @Arguments; if($LASTEXITCODE -ne 0){throw ('dotnet failed: '+($Arguments -join ' '))} }
function Check-Exe([string]$File,[string[]]$Arguments) {
    $process=Start-Process -FilePath $File -ArgumentList $Arguments -PassThru -WindowStyle Hidden
    if(-not $process.WaitForExit(30000)){throw ('Self-check timed out: '+$File)}
    if($process.ExitCode -ne 0){
        # Show the failing check's own report so CI logs say which check failed and why.
        foreach($argument in $Arguments){ $path=$argument.Trim('"'); if($path.EndsWith('.txt') -and (Test-Path -LiteralPath $path)){ Write-Host ('--- '+$path); Get-Content -LiteralPath $path -TotalCount 40 | Write-Host } }
        throw ('Self-check failed: '+$File+' '+$Arguments[0]+' (exit '+$process.ExitCode+')')
    }
}
Run-Dotnet @('run','--project','RMPCS.Tests\RMPCS.Tests.csproj','-c','Release')
# Self-contained: RMPCS runs elevated (also from scheduled tasks without a UAC prompt), so it ships its own .NET runtime
# in the admin-only install folder instead of looking one up through the user's DOTNET_ROOT. See RMPCS.App.csproj.
Run-Dotnet @('publish','RMPCS.App\RMPCS.App.csproj','-c','Release','-r','win-x64','--self-contained','true','-o',$app)
if(-not (Test-Path -LiteralPath (Join-Path $app 'hostfxr.dll')) -or -not (Test-Path -LiteralPath (Join-Path $app 'coreclr.dll'))){throw 'The published app is not self-contained'}
if((Get-Content -LiteralPath (Join-Path $app 'RMPCS.runtimeconfig.json') -Raw) -notmatch '"System\.StartupHookProvider\.IsSupported":\s*false'){throw 'Startup hooks are not disabled in the published app'}
# Installed-files list (Settings > Installed files): SHA-256 of every top-level published file, shipped beside RMPCS.exe.
$fileList=Join-Path $app 'RMPCS.files.txt'; Remove-Item -LiteralPath $fileList -ErrorAction SilentlyContinue
Get-ChildItem -LiteralPath $app -File | Where-Object { $_.Extension -ne '.pdb' -and $_.Name -ne 'RMPCS.files.txt' } | Sort-Object Name | ForEach-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$_.Name } | Set-Content -LiteralPath $fileList -Encoding ascii
Run-Dotnet @('build','RMPCS.Packaging\RMPCS.Packaging.csproj','-c','Release')
# Self-check modes (they write reports to paths on the command line) exist only in this separate check build.
# It is used for the checks below and is never packaged, zipped or shipped.
$checks=Join-Path $release 'AppChecks'
Run-Dotnet @('publish','RMPCS.App\RMPCS.App.csproj','-c','Release','-r','win-x64','--self-contained','true','-p:DevelopmentChecks=true','-o',$checks)
$checkExe=Join-Path $checks 'RMPCS.exe'
$builder=Join-Path $PSScriptRoot 'RMPCS.Packaging\bin\Release\net10.0\RMPCS.Packaging.dll'
$msi=Join-Path $release ('RMPCS-Setup-'+$version+'-x64.msi')
Run-Dotnet @($builder,$app,'Installer\TaskCleanup.ps1',$msi)
Run-Dotnet @($builder,'--verify',$msi,$app,'Installer\TaskCleanup.ps1',$version)
Run-Dotnet @($builder,'--regression-check',$msi,$app,'Installer\TaskCleanup.ps1',$version)
& (Join-Path $PSScriptRoot 'Bootstrap\Build.ps1') -AppPath $app -MsiPath $msi -OutputPath (Join-Path $release 'Bootstrap') -ExpectedVersion $version
$setup=Join-Path $release ('Bootstrap\RMPCS-Setup-'+$version+'-x64.exe')
$portable=Join-Path $release 'Bootstrap\Portable'
foreach($launcher in @($setup,(Join-Path $portable 'Launch-RMPCS.exe'))){
    $launcherInfo=[Diagnostics.FileVersionInfo]::GetVersionInfo($launcher)
    if($launcherInfo.FileVersion -ne ($version+'.0') -or $launcherInfo.ProductVersion -ne $version){throw 'Launcher/release version mismatch'}
}
Check-Exe $setup @('--self-test',('"'+(Join-Path $release 'installer-check.txt')+'"'))
Check-Exe (Join-Path $portable 'Launch-RMPCS.exe') @('--self-test',('"'+(Join-Path $release 'portable-check.txt')+'"'))
Check-Exe $setup @('--progress-ui-check',('"'+(Join-Path $release 'setup-progress-check.txt')+'"'))
Check-Exe (Join-Path $portable 'Launch-RMPCS.exe') @('--progress-ui-check',('"'+(Join-Path $release 'portable-progress-check.txt')+'"'))
Check-Exe $checkExe @('--backup-acl-check')
Check-Exe $checkExe @('--diagnostic-read-check',('"'+(Join-Path $release 'diagnostic-read-check.txt')+'"'))
Check-Exe $checkExe @('--theme-ui-check',('"'+(Join-Path $release 'theme-ui-check.txt')+'"'))
Check-Exe $checkExe @('--sidebar-ui-check',('"'+(Join-Path $release 'sidebar-ui-check.txt')+'"'))
Check-Exe $checkExe @('--presentation-ui-check',('"'+(Join-Path $release 'presentation-ui-check.txt')+'"'))
Check-Exe $checkExe @('--unified-settings-ui-check',('"'+(Join-Path $release 'unified-settings-ui-check.txt')+'"'))
Check-Exe $checkExe @('--setup-wizard-ui-check',('"'+(Join-Path $release 'setup-wizard-ui-check.txt')+'"'))
Check-Exe $checkExe @('--tray-menu-ui-check',('"'+(Join-Path $release 'tray-menu-ui-check.txt')+'"'))
Check-Exe $checkExe @('--file-tools-ui-check',('"'+(Join-Path $release 'file-tools-ui-check.txt')+'"'))
Check-Exe $checkExe @('--drive-ui-check',('"'+(Join-Path $release 'drive-ui-check.txt')+'"'))
Check-Exe $checkExe @('--drive-read-check',('"'+(Join-Path $release 'drive-read-check.txt')+'"'))
Check-Exe $checkExe @('--monitor-ui-check',('"'+(Join-Path $release 'monitor-ui-check.txt')+'"'))
Check-Exe $checkExe @('--overlay-startup-ui-check',('"'+(Join-Path $release 'overlay-startup-ui-check.txt')+'"'))
Check-Exe $checkExe @('--monitor-read-check',('"'+(Join-Path $release 'monitor-read-check.txt')+'"'))
if($DesktopChecks) {
    Check-Exe $checkExe @('--smoke-test')
    Check-Exe $setup @('--smoke-test')
    Check-Exe $checkExe @('--tray-smoke-test',('"'+(Join-Path $release 'tray-check.txt')+'"'))
}
Copy-Item README.md,RUNTIMES.md,ROADMAP.md -Destination $portable -Force
$portableZip=Join-Path $PSScriptRoot ('artifacts\RMPCS-v'+$version+'-win-x64-portable.zip')
Compress-Archive -Path (Join-Path $portable '*') -DestinationPath $portableZip -Force
& (Join-Path $PSScriptRoot 'Bootstrap\Build-Redist.ps1') -OutputPath (Join-Path $release 'Redist')
& (Join-Path $PSScriptRoot 'Bootstrap\Build.ps1') -AppPath $app -MsiPath $msi -OutputPath (Join-Path $release 'Bootstrap') -ExpectedVersion $version -OfflineRedistPath (Join-Path $release 'Redist')
$offlineSetup=Join-Path $release ('Bootstrap\RMPCS-Offline-Setup-'+$version+'-x64.exe')
$offlinePortable=Join-Path $release 'Bootstrap\OfflinePortable'
foreach($launcher in @($offlineSetup,(Join-Path $offlinePortable 'Launch-RMPCS.exe'))){$info=[Diagnostics.FileVersionInfo]::GetVersionInfo($launcher);if($info.FileVersion -ne ($version+'.0') -or $info.ProductVersion -ne $version){throw 'Offline launcher/release version mismatch'}}
Check-Exe $offlineSetup @('--self-test',('"'+(Join-Path $release 'offline-installer-check.txt')+'"'))
Check-Exe (Join-Path $offlinePortable 'Launch-RMPCS.exe') @('--self-test',('"'+(Join-Path $release 'offline-portable-check.txt')+'"'))
Check-Exe $offlineSetup @('--progress-ui-check',('"'+(Join-Path $release 'offline-setup-progress-check.txt')+'"'))
Check-Exe (Join-Path $offlinePortable 'Launch-RMPCS.exe') @('--progress-ui-check',('"'+(Join-Path $release 'offline-portable-progress-check.txt')+'"'))
Check-Exe $checkExe @('--sensor-package-check',('"'+(Join-Path $release 'Redist\PawnIO_setup.exe')+'"'),('"'+(Join-Path $release 'offline-sensor-package-check.txt')+'"'))
Check-Exe $checkExe @('--offline-redist-check',('"'+(Join-Path $release 'Redist')+'"'),('"'+(Join-Path $release 'offline-redist-check.txt')+'"'))
$offlineZip=Join-Path $PSScriptRoot ('artifacts\RMPCS-v'+$version+'-win-x64-offline-portable.zip')
Compress-Archive -Path (Join-Path $offlinePortable '*') -DestinationPath $offlineZip -Force
$iconsZip=Join-Path $PSScriptRoot ('artifacts\RMPCS-v'+$version+'-icons.zip')
Compress-Archive -Path Assets\RMPCS.ico,Assets\RMPCS.png,Assets\README.md -DestinationPath $iconsZip -Force
$bundle=Join-Path $PSScriptRoot ('artifacts\RMPCS-v'+$version)
New-Item -ItemType Directory -Force -Path $bundle | Out-Null
Copy-Item $setup,README.md,RUNTIMES.md,ROADMAP.md,RELEASE-NOTES.md -Destination $bundle -Force
Copy-Item $portable -Destination $bundle -Recurse -Force
$source=Join-Path $bundle 'Source'
New-Item -ItemType Directory -Force -Path $source | Out-Null
foreach($folder in @('RMPCS.App','RMPCS.Core','RMPCS.Tests','RMPCS.Packaging','Installer','Bootstrap','Assets')) {
    $target=Join-Path $source $folder
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    Get-ChildItem -LiteralPath $folder -File | Copy-Item -Destination $target -Force
}
New-Item -ItemType Directory -Force -Path (Join-Path $source 'Assets\Fonts') | Out-Null
Get-ChildItem Assets\Fonts -File | Copy-Item -Destination (Join-Path $source 'Assets\Fonts') -Force
New-Item -ItemType Directory -Force -Path (Join-Path $source 'Assets\ThemeWallpapers') | Out-Null
Get-ChildItem Assets\ThemeWallpapers -File | Copy-Item -Destination (Join-Path $source 'Assets\ThemeWallpapers') -Force
New-Item -ItemType Directory -Force -Path (Join-Path $source 'Assets\SensorLicenses') | Out-Null
Get-ChildItem Assets\SensorLicenses -File | Copy-Item -Destination (Join-Path $source 'Assets\SensorLicenses') -Force
Copy-Item Build-Release.ps1,Sign-Release.ps1,CODE-SIGNING-POLICY.md,NuGet.Config,.gitignore,README.md,RUNTIMES.md,ROADMAP.md,RELEASE-NOTES.md,release-version.txt,THIRD-PARTY-NOTICES.md,SENSOR-SECURITY.md,FILE-CLEANUP-SECURITY.md -Destination $source -Force
New-Item -ItemType Directory -Force -Path (Join-Path $source '.github\workflows') | Out-Null
Get-ChildItem .github\workflows -File | Copy-Item -Destination (Join-Path $source '.github\workflows') -Force
New-Item -ItemType Directory -Force -Path (Join-Path $source '.github\scripts') | Out-Null
Get-ChildItem .github\scripts -File | Copy-Item -Destination (Join-Path $source '.github\scripts') -Force
$fullZip=Join-Path $PSScriptRoot ('artifacts\RMPCS-v'+$version+'.zip')
Compress-Archive -Path (Join-Path $bundle '*') -DestinationPath $fullZip -Force
$files=@($setup,$offlineSetup,$portableZip,$offlineZip,$iconsZip,$fullZip,(Join-Path $PSScriptRoot 'RUNTIMES.md'),$fileList)
$files | ForEach-Object { (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($_) } | Set-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') -Encoding ascii
Write-Output ('Packaged RMPCS '+$version+'. No runtime installation, startup registration or maintenance performed.')
