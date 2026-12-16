param([Parameter(Mandatory=$true)][string]$OutputPath)
$ErrorActionPreference='Stop'
$target=[IO.Path]::GetFullPath($OutputPath)
New-Item -ItemType Directory -Force -Path $target | Out-Null
$sensor=Get-Content -LiteralPath (Join-Path $PSScriptRoot '../RMPCS.App/SensorComponents.cs') -Raw
function Constant([string]$Text,[string]$Name){$m=[regex]::Match($Text,('const string '+$Name+' = "([^"]+)";'));if(!$m.Success){throw "Missing package pin: $Name"};$m.Groups[1].Value}
$packages=@(
    @{Name='PawnIO_setup.exe';Url=(Constant $sensor 'DriverUrl');Hash=(Constant $sensor 'DriverHash');Algorithm='SHA256';Limit=8MB},
    @{Name='LibreHardwareMonitor.NET.10.zip';Url=(Constant $sensor 'LibraryUrl');Hash=(Constant $sensor 'LibraryHash');Algorithm='SHA256';Limit=12MB}
)
# Only HTTPS official hosts; no cookies, credentials, arbitrary redirects or execution.
function Fetch([string]$Url,[string]$File,[long]$Limit){
    $handler=[Net.Http.HttpClientHandler]::new();$handler.AllowAutoRedirect=$false;$handler.UseCookies=$false;$handler.UseDefaultCredentials=$false
    $client=[Net.Http.HttpClient]::new($handler);$client.Timeout=[TimeSpan]::FromMinutes(5)
    try{
        $address=[uri]$Url
        for($redirect=0;$redirect -lt 5;$redirect++){
            if($address.Scheme -ne 'https' -or $address.Port -ne 443 -or $address.UserInfo -or $address.Host -notin @('github.com','release-assets.githubusercontent.com','objects.githubusercontent.com','codeload.github.com')){throw 'Unapproved redist download address'}
            $response=$client.GetAsync($address,[Net.Http.HttpCompletionOption]::ResponseHeadersRead).GetAwaiter().GetResult()
            try{
                if([int]$response.StatusCode -in 301,302,303,307,308){$address=[uri]::new($address,$response.Headers.Location);continue}
                [void]$response.EnsureSuccessStatusCode();if($response.Content.Headers.ContentLength -gt $Limit){throw 'Redist download too large'}
                $input=$response.Content.ReadAsStreamAsync().GetAwaiter().GetResult();$output=[IO.File]::Open($File,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
                try{$buffer=[byte[]]::new(81920);$total=0L;while(($n=$input.Read($buffer,0,$buffer.Length)) -gt 0){$total+=$n;if($total -gt $Limit){throw 'Redist download exceeded limit'};$output.Write($buffer,0,$n)}}catch{$output.Dispose();Remove-Item -LiteralPath $File -Force -ErrorAction SilentlyContinue;throw}finally{$input.Dispose();$output.Dispose()}
                return
            }finally{$response.Dispose()}
        }
        throw 'Too many redist redirects'
    }finally{$client.Dispose();$handler.Dispose()}
}
foreach($package in $packages){
    $file=Join-Path $target $package.Name
    if(!(Test-Path -LiteralPath $file)){
        if($package.Name -eq 'LibreHardwareMonitor.NET.10.zip'){
            # Two hosted runners got a stale 504 route for the bare release URL. Use the same
            # official asset with an independent CDN cache key; on gateway failure retry bare once.
            try{Fetch ($package.Url+'?download=1') $file $package.Limit}
            catch{
                $cause=$_.Exception
                while($cause.InnerException){$cause=$cause.InnerException}
                if($cause -isnot [Net.Http.HttpRequestException] -or [int]$cause.StatusCode -notin 502,503,504){throw}
                Write-Warning 'Official LibreHardwareMonitor download hit a gateway error; retrying the same pinned asset.'
                Fetch $package.Url $file $package.Limit
            }
        }else{Fetch $package.Url $file $package.Limit}
    }
    if((Get-Item -LiteralPath $file).Length -gt $package.Limit -or (Get-FileHash -LiteralPath $file -Algorithm $package.Algorithm).Hash -ne $package.Hash){throw ('Redist integrity check failed: '+$package.Name)}
    Write-Output ('Verified prerequisite: '+$package.Name)
}
# Corresponding upstream sources accompany redistributable sensor binaries, including PawnIO's submodule.
$sources=@(
    @{Repo='namazso/PawnIO.Setup';Commit='c14a8567b881a92e54d26fe00d78491f67928a58';Name='PawnIO.Setup-2.2.0-release-repository.zip'},
    @{Repo='namazso/PawnIO';Commit='1514528275056929b526bf2f388dc5443ff463f8';Name='PawnIO-2.2.0-source.zip'},
    @{Repo='namazso/PawnPP';Commit='e64e4c37b2d8ba0d8ee57205faf8183aee12c438';Name='PawnPP-source.zip'},
    @{Repo='namazso/PawnIO.Modules';Commit='ceb5e5b9fcbda1d3bb33705d0036fba1c3214532';Name='PawnIO.Modules-0.1.6-source.zip'},
    @{Repo='LibreHardwareMonitor/LibreHardwareMonitor';Commit='3d331e3370efb858411f19511373eff65a218701';Name='LibreHardwareMonitor-0.9.6-source.zip'}
)
$sourceRoot=Join-Path $target 'Sources';New-Item -ItemType Directory -Force -Path $sourceRoot | Out-Null
foreach($source in $sources){$file=Join-Path $sourceRoot $source.Name;if(!(Test-Path -LiteralPath $file)){Fetch ('https://codeload.github.com/'+$source.Repo+'/zip/'+$source.Commit) $file 50MB}}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../THIRD-PARTY-NOTICES.md') -Destination $target -Force
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot '../Assets/SensorLicenses') -File | Copy-Item -Destination $target -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'OFFLINE-README.md') -Destination (Join-Path $target 'README.md') -Force
@{Packages=$packages;Sources=$sources}|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $target 'PROVENANCE.json') -Encoding utf8
Get-ChildItem -LiteralPath $target -Recurse -File | Where-Object Name -ne 'SHA256SUMS.txt' | Sort-Object FullName | ForEach-Object {(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetRelativePath($target,$_.FullName).Replace('\','/')} | Set-Content -LiteralPath (Join-Path $target 'SHA256SUMS.txt') -Encoding ascii
Write-Output 'Offline sensor packages prepared. No driver or application installed. (RMPCS is self-contained, so no .NET runtime installer is bundled.)'
