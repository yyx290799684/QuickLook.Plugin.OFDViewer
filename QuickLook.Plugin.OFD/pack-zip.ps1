
$ErrorActionPreference = "Stop"

$pluginName = "QuickLook.Plugin.OFDViewer"

$projectDir = $PSScriptRoot
$releaseDir = Join-Path $projectDir "bin\Release"

$zipFile = Join-Path $projectDir "$pluginName.zip"
$pluginFile = Join-Path $projectDir "$pluginName.qlplugin"

if (!(Test-Path $releaseDir)) {
    throw "Release directory not found."
}

Remove-Item $zipFile -Force -ErrorAction SilentlyContinue
Remove-Item $pluginFile -Force -ErrorAction SilentlyContinue

# 进入 Release 目录
Push-Location $releaseDir

try {
    # 直接压缩当前目录下的全部内容，递归保留子目录
    Compress-Archive -Path ".\*" -DestinationPath $zipFile -Force
}
finally {
    Pop-Location
}

# 输出 QuickLook 插件文件
Move-Item $zipFile $pluginFile -Force

Write-Host "Package created: $pluginFile"
