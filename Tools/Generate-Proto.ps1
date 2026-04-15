param(
    [string]$ProtocPath = "E:\Apps\protoc-33.1-win64\bin\protoc.exe",
    [string]$CommonProtoRoot = "E:\Projects\Demo.TBS.Common\Proto"
)

$serverRoot = Split-Path -Parent $PSScriptRoot
$generatedRoot = Join-Path $serverRoot "Proto\Generated"
$roundProto = Join-Path $serverRoot "Proto\FightRoundModule.proto"

if (-not (Test-Path $generatedRoot)) {
    New-Item -ItemType Directory -Path $generatedRoot | Out-Null
}

Copy-Item (Join-Path $CommonProtoRoot "out\CSharp\CommonModule.cs") (Join-Path $generatedRoot "CommonModule.cs") -Force
Copy-Item (Join-Path $CommonProtoRoot "out\CSharp\FightModule.cs") (Join-Path $generatedRoot "FightModule.cs") -Force

& $ProtocPath "-I=$CommonProtoRoot" "-I=$($serverRoot)\Proto" "--csharp_out=$generatedRoot" $roundProto
if ($LASTEXITCODE -ne 0) {
    throw "protoc generation failed."
}

Write-Host "proto generation complete."
