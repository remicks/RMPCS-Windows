param([Parameter(Mandatory=$true)][string]$InstallRoot)
$ErrorActionPreference = 'Stop'
# Runs only as an elevated MSI uninstall action, before installed files are removed.
# Never changes startup entries or tasks belonging to other applications.
$programFiles64 = if ($env:ProgramW6432) { $env:ProgramW6432 } else { $env:ProgramFiles }
$expectedRoot = [IO.Path]::GetFullPath((Join-Path $programFiles64 'Degenerates Inc\RMPCS')).TrimEnd('\')
$actualRoot = [IO.Path]::GetFullPath($InstallRoot).TrimEnd('\','.')
if ($actualRoot -ne $expectedRoot) { throw 'Unexpected RMPCS installation directory.' }
$expectedExe = Join-Path $expectedRoot 'RMPCS.exe'
$lease = New-Object Threading.Mutex($false, 'Global\DegeneratesInc.RMPCS.Maintenance')
$owned = $false
try {
    try { $owned = $lease.WaitOne(0) } catch [Threading.AbandonedMutexException] { $owned = $true }
    if (-not $owned) { throw 'RMPCS maintenance is running. Wait for it to finish, close RMPCS, and retry uninstall.' }
    # v1.0.8: only the two "RMPCS is busy" checks may stop the uninstall. Anything else (Task Scheduler stopped,
    # a policy blocking COM or registry access) is reported as a warning so RMPCS can still be removed.
    $busy = $null
    try {
        $service = New-Object -ComObject 'Schedule.Service'
        $service.Connect()
        $folder = $service.GetFolder('\')
        $names = @()
        foreach ($task in $folder.GetTasks(1)) {
            if ($task.Name -notmatch '^DegeneratesInc\.RMPCS\.(Startup|Maintenance)\.S-1-[0-9-]+$') { continue }
            $actions = $task.Definition.Actions
            if ($actions.Count -ne 1) { continue }
            $action = $actions.Item(1)
            if ($action.Type -ne 0 -or [IO.Path]::GetFullPath($action.Path) -ne $expectedExe) { continue }
            if ($task.GetInstances(0).Count -gt 0) { $busy = 'A scheduled RMPCS session is active. Close RMPCS or wait for maintenance to finish, then retry.'; break }
            $names += $task.Name
        }
        if (-not $busy) { foreach ($name in $names) { try { $folder.DeleteTask($name, 0) } catch { Write-Warning "Could not remove task ${name}: $_" } } }
    } catch { Write-Warning "RMPCS tasks could not be checked: $_" }
    if ($busy) { throw $busy }
    # Remove only our exact installed launch command. Preserve entries for portable copies.
    # Loaded user hives can be cleaned without loading or rewriting offline profiles.
    $runPath = 'Software\Microsoft\Windows\CurrentVersion\Run'
    $commands = @(('"' + $expectedExe + '" --windows-startup'), ('"' + $expectedExe + '" --windows-startup --start-in-tray'))
    $startupLauncher = Join-Path $expectedRoot 'RMPCS.Startup.exe'
    $commands += @(('"' + $startupLauncher + '" --windows-startup'), ('"' + $startupLauncher + '" --windows-startup --start-in-tray'))
    function Remove-OwnedStartup([Microsoft.Win32.RegistryKey]$root, [string]$path) {
        $key = $root.OpenSubKey($path, $true)
        try { if ($null -ne $key -and $commands -contains $key.GetValue('RustysPCToolkit', $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)) { $key.DeleteValue('RustysPCToolkit', $false) } }
        finally { if ($null -ne $key) { $key.Dispose() } }
    }
    try {
        $machineHive = [Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::LocalMachine, [Microsoft.Win32.RegistryView]::Registry64)
        $usersHive = [Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::Users, [Microsoft.Win32.RegistryView]::Registry64)
        try {
            Remove-OwnedStartup $machineHive $runPath
            foreach ($userHive in $usersHive.GetSubKeyNames()) {
                if ($userHive -match '^S-1-[0-9-]+$') { try { Remove-OwnedStartup $usersHive ($userHive + '\' + $runPath) } catch { Write-Warning "Startup entry for $userHive was not removed: $_" } }
            }
        } finally { $machineHive.Dispose(); $usersHive.Dispose() }
    } catch { Write-Warning "Windows startup entries could not be checked: $_" }
    # Remove the verified update setups RMPCS keeps in the admin-only %ProgramFiles%\RMPCS-Updates folder. Only
    # RMPCS's own file names are deleted, linked folders are not entered, and the folders go only when empty.
    try {
        function Test-Linked([string]$Path) { ([IO.File]::GetAttributes($Path) -band [IO.FileAttributes]::ReparsePoint) -ne 0 }
        $updates = Join-Path $programFiles64 'RMPCS-Updates'
        $cache = Join-Path $updates 'verified-setups'
        if ((Test-Path -LiteralPath $updates -PathType Container) -and -not (Test-Linked $updates)) {
            if ((Test-Path -LiteralPath $cache -PathType Container) -and -not (Test-Linked $cache)) {
                foreach ($file in [IO.Directory]::GetFiles($cache)) {
                    $name = [IO.Path]::GetFileName($file)
                    if ($name -cmatch '^RMPCS-Setup-[0-9A-Za-z.+-]+-x64\.exe(\.[0-9a-f]{32}\.partial)?$') {
                        try { [IO.File]::Delete($file) } catch { Write-Warning "Saved update setup ${name} was not removed: $_" }
                    }
                }
                if ([IO.Directory]::GetFileSystemEntries($cache).Length -eq 0) { [IO.Directory]::Delete($cache) }
            }
            $gate = Join-Path $updates 'update.lock'
            if ((Test-Path -LiteralPath $gate -PathType Leaf) -and -not (Test-Linked $gate)) {
                try { [IO.File]::Delete($gate) } catch { Write-Warning "The update lock file was not removed: $_" }
            }
            if ([IO.Directory]::GetFileSystemEntries($updates).Length -eq 0) { [IO.Directory]::Delete($updates) }
        }
    } catch { Write-Warning "Saved RMPCS update setups could not be removed: $_" }
} finally {
    if ($owned) { $lease.ReleaseMutex() }
    $lease.Dispose()
}
