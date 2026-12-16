param(
    [Parameter(Mandatory=$true)][string]$Game,
    [string]$Wardrobe = "$Game\BepInEx\plugins\WardrobeAPI\Wardrobe.dll"
)

$ErrorActionPreference = 'Stop'
$managed = "$Game\Wish Upon A Llama_Data\Managed"
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$refs = @(
    "$Game\BepInEx\core\BepInEx.dll", $Wardrobe
    "$managed\mscorlib.dll", "$managed\System.dll", "$managed\System.Core.dll"
    "$managed\UnityEngine.JSONSerializeModule.dll", "$managed\UnityEngine.dll", "$managed\UnityEngine.CoreModule.dll"
    "$managed\Assembly-CSharp.dll", "$managed\netstandard.dll"
)
$options = foreach ($file in $refs) { "/r:$file" }
& $compiler /nologo /noconfig /nostdlib /target:library /optimize+ $options "/out:$PSScriptRoot\IslandNotes.dll" "$PSScriptRoot\IslandNotes.cs"
if ($LASTEXITCODE) { throw 'Build failed' }
