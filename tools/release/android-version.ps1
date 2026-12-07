param([Parameter(Mandatory)][string]$Tag)
# v1.6.2 -> versionName 1.6.2, versionCode 10602 (always above the hand-made codes 1..9)
if ($Tag -notmatch '^v(\d+)\.(\d+)\.(\d+)$') { throw "Tag invalide '$Tag' : attendu vX.Y.Z (chiffres seulement)." }
"name=$($Matches[1]).$($Matches[2]).$($Matches[3])"
"code=$([int]$Matches[1] * 10000 + [int]$Matches[2] * 100 + [int]$Matches[3])"
