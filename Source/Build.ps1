param([Parameter(Mandatory=$true)][string]$Game)
$ErrorActionPreference='Stop'
$managed=Join-Path $Game 'Wish Upon A Llama_Data\Managed'
$core=Join-Path $Game 'BepInEx\core'
$refs=Get-ChildItem $managed -Filter '*.dll' | Where-Object Name -Match '^UnityEngine.*\.dll$|^Unity\.(TextMeshPro|InputSystem)\.dll$|^netstandard\.dll$|^Assembly-CSharp\.dll$|^Newtonsoft\.Json\.dll$'
$references=foreach ($ref in $refs) { '/r:' + $ref.FullName }
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$common = @('/nologo','/nowarn:1701','/noconfig','/nostdlib','/target:library','/optimize+',
    "/r:$managed\mscorlib.dll","/r:$managed\System.dll","/r:$managed\System.Core.dll","/r:$core\BepInEx.dll")

$runtime = @(
    'Wardrobe','Registration','PackReader','PackCache','LocalCache'
    'SheetFile','TexturePool','Piece','ShopIcon'
    'Catalog','Changes','PlayerWardrobe','Offers','MatchingSets'
    'ClothingLayers','ArtworkLayers','OutfitRenderer','PortraitLayers'
    'Plugin','Layer','Shop','Jewelry','Extras','TownWardrobe'
    'AnimalTraits','AnimalHooks','TraitSaves','TraitArt','CoatColors','TraitWarning','TraitRules','LegendaryStar','TraitOdds','TraitPicker','TraitPages'
    'TraitCatalog','TraitEvents','TraitAppearance','Patterns','AnimalPoses','PatternSheet','PatternArt'
    'BreedingPairs','TraitForecast','BabyPictures','AnimalChanges','AnimalClothing','AnimalShop','AnimalOutfitSaves'
    'AnimalDresser','DressingRoom','DressingControls','DressingChanges'
) | ForEach-Object { Join-Path $PSScriptRoot "$_.cs" }

& $compiler $common "/out:$PSScriptRoot\Wardrobe.dll" "/r:$core\0Harmony.dll" $references $runtime "/resource:$PSScriptRoot\TownFrames.txt,TownFrames" "/resource:$PSScriptRoot\AnimalFrames.txt,AnimalFrames"
if ($LASTEXITCODE) { throw 'Build failed' }

if (Test-Path "$PSScriptRoot\Editor.cs") {
    $editor = @(
        'Editor','Workspace','Welcome','Templates','Inspector','WardrobeTabs','Artwork','Sheet','PackFile','Fitting','Validation','Guides'
        'PreviewTools','History','FileMenu','Conditions','PackTools','NpcEditor','TownPreview'
        'AnimalFiles','AnimalEditor','AnimalPreview','AnimalArtwork'
        'AnimalGuides','AsepriteFile','PatternEditor','AnimalClothesEditor','BreedingEditor'
    ) | ForEach-Object { Join-Path $PSScriptRoot "$_.cs" }

    & $compiler $common "/out:$PSScriptRoot\WardrobeAPIEditor.dll" "/r:$managed\System.IO.Compression.dll" "/r:$PSScriptRoot\Wardrobe.dll" $references $editor "/resource:$PSScriptRoot\Closet.png,Closet" "/resource:$PSScriptRoot\TownPreviews.txt,TownPreviews"
    if ($LASTEXITCODE) { throw 'Editor build failed' }
}
