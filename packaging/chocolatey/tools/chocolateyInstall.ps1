$ErrorActionPreference = 'Stop'

$toolsDir = Split-Path -Parent $MyInvocation.MyCommand.Definition

$packageArgs = @{
    packageName    = $env:ChocolateyPackageName
    unzipLocation  = $toolsDir
    url64bit       = 'https://github.com/fasterinnerlooper/mdterm/releases/download/vVERSION_PLACEHOLDER/mdterm-win-x64.zip'
    checksum64     = 'SHA256_WIN_PLACEHOLDER'
    checksumType64 = 'sha256'
}

Install-ChocolateyZipPackage @packageArgs

# Chocolatey shims mdterm.exe into its bin directory, which is already on PATH.
# 1.3.7 also added the tools directory to the user PATH; remove that entry so
# upgraded installs don't keep a duplicate that dangles after uninstall.
if (Get-Command Uninstall-ChocolateyPath -ErrorAction SilentlyContinue) {
    Uninstall-ChocolateyPath -PathToUninstall $toolsDir -PathType 'User'
}
