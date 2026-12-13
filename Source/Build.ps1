param([Parameter(Mandatory=$true)][string]$Game)
$ErrorActionPreference='Stop'
$managed=Join-Path $Game 'Wish Upon A Llama_Data\Managed'
$core=Join-Path $Game 'BepInEx\core'
$refs=Get-ChildItem $managed -Filter '*.dll' | Where-Object Name -Match '^UnityEngine.*\.dll$|^Unity\.(TextMeshPro|InputSystem)\.dll$|^netstandard\.dll$|^Assembly-CSharp\.dll$|^Newtonsoft\.Json\.dll$'
$references=foreach ($ref in $refs) { '/r:' + $ref.FullName }
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /nowarn:1701 /noconfig /nostdlib "/r:$managed\mscorlib.dll" "/r:$managed\System.dll" "/r:$managed\System.Core.dll" /target:library /optimize+ "/out:$PSScriptRoot\Wardrobe.dll" "/r:$core\BepInEx.dll" "/r:$core\0Harmony.dll" $references "$PSScriptRoot\Wardrobe.cs" "$PSScriptRoot\Plugin.cs" "$PSScriptRoot\Layer.cs" "$PSScriptRoot\Shop.cs" "$PSScriptRoot\Jewelry.cs" "$PSScriptRoot\Extras.cs"
if ($LASTEXITCODE) { throw 'Build failed' }
if (Test-Path "$PSScriptRoot\Editor.cs") {
    & $compiler /nologo /nowarn:1701 /noconfig /nostdlib "/r:$managed\mscorlib.dll" "/r:$managed\System.dll" "/r:$managed\System.Core.dll" /target:library /optimize+ "/out:$PSScriptRoot\WardrobeAPIEditor.dll" "/r:$managed\System.IO.Compression.dll" "/r:$core\BepInEx.dll" "/r:$PSScriptRoot\Wardrobe.dll" $references "$PSScriptRoot\Editor.cs" "$PSScriptRoot\Artwork.cs" "$PSScriptRoot\Sheet.cs" "$PSScriptRoot\PackFile.cs" "$PSScriptRoot\Fitting.cs" "$PSScriptRoot\Validation.cs" "$PSScriptRoot\Guides.cs" "$PSScriptRoot\PreviewTools.cs" "$PSScriptRoot\History.cs" "$PSScriptRoot\FileMenu.cs" "$PSScriptRoot\Conditions.cs" "$PSScriptRoot\PackTools.cs"
    if ($LASTEXITCODE) { throw 'Editor build failed' }
}
