# Signs with the Certum Open Source certificate of MaxaSoft. ONLY while the code is public on GitHub.
# Needs SimplySign Desktop with a login. The signing script and the certificate are not part of this repository.
param([Parameter(Mandatory = $true, ValueFromRemainingArguments = $true)][string[]]$Files)
$ErrorActionPreference = 'Stop'
$script = Get-ChildItem (Join-Path $env:USERPROFILE '.claude\obsht\MaxaSoft-*\sign-certum.ps1') | Select-Object -First 1
if (-not $script) { throw 'sign-certum.ps1 not found' }
& $script.FullName @Files
