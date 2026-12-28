# 릴리즈에 올릴 ZIP 과 SHA-256 을 artifacts 폴더에 만든다. 버전은 PhotoTimeline.App.csproj 의 Version 을 쓴다.
#   powershell -ExecutionPolicy Bypass -File scripts\Publish-Release.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$project = Join-Path $root 'PhotoTimeline.App.csproj'
$version = ([xml](Get-Content $project -Raw -Encoding UTF8)).SelectSingleNode('//Version').InnerText
$name = "PhotoTimeline-$version-win-x64"
$artifacts = Join-Path $root 'artifacts'
$output = Join-Path $artifacts $name
$zip = "$output.zip"

foreach ($old in @($output, $zip, "$zip.sha256")) {
    if (Test-Path $old) { Remove-Item $old -Recurse -Force }
}

dotnet publish $project -c Release -r win-x64 --self-contained true -o $output --artifacts-path (Join-Path $artifacts 'build') -p:DebugType=none "-p:PathMap=$root=/src" --nologo
if ($LASTEXITCODE -ne 0) { throw '게시하지 못했습니다.' }

# 함께 배포하는 .NET 런타임의 라이선스
$dotnet = Split-Path (Get-Command dotnet).Source
Copy-Item (Join-Path $dotnet 'LICENSE.txt') (Join-Path $output 'DOTNET-LICENSE.txt')
Copy-Item (Join-Path $dotnet 'ThirdPartyNotices.txt') (Join-Path $output 'DOTNET-THIRD-PARTY-NOTICES.txt')

# Windows PowerShell 의 Compress-Archive 는 경로를 \ 로 적어 다른 압축 프로그램에서 잘못 풀린다
& "$env:SystemRoot\System32\tar.exe" -a -c -f $zip -C $artifacts $name
if ($LASTEXITCODE -ne 0) { throw 'ZIP 을 만들지 못했습니다.' }
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$zip.sha256", "$hash  $name.zip`n")
Write-Host "$zip"
Write-Host "SHA-256 $hash"
