param([Parameter(Mandatory=$true)][string]$Game)
$ErrorActionPreference='Stop'
$managed=Join-Path $Game 'Wish Upon A Llama_Data\Managed'
$core=Join-Path $Game 'BepInEx\core'
$refs=Get-ChildItem $managed -Filter '*.dll' | Where-Object Name -Match '^UnityEngine.*\.dll$|^Unity\.(TextMeshPro|InputSystem)\.dll$|^netstandard\.dll$|^Assembly-CSharp\.dll$|^Newtonsoft\.Json\.dll$'
$references=foreach ($ref in $refs) { '/r:' + $ref.FullName }
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$common = @('/nologo','/nowarn:1701','/noconfig','/nostdlib','/target:library','/optimize+',
    "/r:$managed\mscorlib.dll","/r:$managed\System.dll","/r:$managed\System.Core.dll","/r:$core\BepInEx.dll")

$runtime = foreach ($folder in 'Core','Clothing','Animals','Items','Characters','Maps') {
    Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $folder) -Filter '*.cs' -File |
        Sort-Object Name | Select-Object -ExpandProperty FullName
}
& $compiler $common "/out:$PSScriptRoot\Wardrobe.dll" "/r:$core\0Harmony.dll" $references $runtime "/resource:$PSScriptRoot\Clothing\TownFrames.txt,TownFrames"
if ($LASTEXITCODE) { throw 'Build failed' }

$editorDir = Join-Path $PSScriptRoot 'Editor'
if (Test-Path -LiteralPath "$editorDir\Editor.cs") {
    $editor = Get-ChildItem -LiteralPath $editorDir -Filter '*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName
    $art = foreach ($file in 'Closet.png','TownPreviews.txt','AnimalFrames.txt') {
        "/resource:$editorDir\$file,$([IO.Path]::GetFileNameWithoutExtension($file))"
    }
    & $compiler $common "/out:$PSScriptRoot\WardrobeAPIEditor.dll" "/r:$managed\System.IO.Compression.dll" "/r:$PSScriptRoot\Wardrobe.dll" $references $editor $art
    if ($LASTEXITCODE) { throw 'Editor build failed' }
}
