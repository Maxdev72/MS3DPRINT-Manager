param([Parameter(Mandatory)][string]$Tag)
# v1.6.2 -> versionName 1.6.2, versionCode 10602 (always above the hand-made codes 1..9)
$v = [version]$Tag.TrimStart('v')
"name=$($v.ToString(3))"
"code=$($v.Major * 10000 + $v.Minor * 100 + $v.Build)"
