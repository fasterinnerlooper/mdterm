$ErrorActionPreference = 'Stop'

# The zip contents and the mdterm.exe shim are removed by Chocolatey. This only
# cleans up the user PATH entry that the 1.3.7 package added.
$toolsDir = Split-Path -Parent $MyInvocation.MyCommand.Definition

if (Get-Command Uninstall-ChocolateyPath -ErrorAction SilentlyContinue) {
    Uninstall-ChocolateyPath -PathToUninstall $toolsDir -PathType 'User'
}
