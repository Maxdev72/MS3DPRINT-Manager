param([Parameter(Mandatory)][string]$Tag)
# Same rule as AppUpdateCheck.VersionCode (Core/Mobile), checked by AppVersionTests:
# v1.6.5 -> name 1.6.5, code 1060599 ; v1.6.5-essai.2 -> name 1.6.5-essai.2, code 1060502 (trials just below their release).
if ($Tag -notmatch '^v(\d+)\.(\d+)\.(\d+)(-essai\.([1-9]|[1-8]\d|9[0-8]))?$') { throw "Tag invalide '$Tag' : attendu vX.Y.Z ou vX.Y.Z-essai.N (N de 1 à 98)." }
$trial = if ($Matches[5]) { [int]$Matches[5] } else { 99 }
"name=$($Tag.Substring(1))"
"code=$(([int]$Matches[1] * 10000 + [int]$Matches[2] * 100 + [int]$Matches[3]) * 100 + $trial)"
