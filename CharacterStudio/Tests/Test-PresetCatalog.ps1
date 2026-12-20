$ErrorActionPreference='Stop'
$r="$PSScriptRoot/../Runtime"
Add-Type -Path "$r/FaceDraft.cs","$r/OutfitSet.cs","$r/StudioSettings.cs","$r/StudioLook.cs","$r/SkinLayers.cs","$r/Outfit.cs","$r/FaceVariation.cs","$r/PresetCatalog.cs","$r/StudioPresets.cs"
$dna=[System.Collections.Generic.Dictionary[string,single]]::new()
foreach ($id in ('headWidth jawsSize jawsPosition mandibleSize chinSize chinPosition chinPronounced cheekWidth cheekPronounced cheekSize cheekPosition lowCheekPosition lowCheekPronounced eyeSize eyeSpacing eyeRotation EyePosition BrowPosition noseSize noseWidth nosePronounced noseCurve noseInclination nosePosition mouthSize lipsSize foreheadSize foreheadPosition earsSize earsPosition earsRotation earsPitch earsYaw' -split ' ')) { $dna[$id]=0.5 }
function New-PresetProfile([bool]$beard) {
    $profile=[CharacterStudio.FaceProfile]::new($dna)
    [CharacterStudio.StudioSettings]::Attach($profile)
    [CharacterStudio.Outfit]::Attach($profile,$beard)
    return $profile
}
function Get-PresetFingerprint($profile) {
    $colors=foreach ($ch in [Enum]::GetValues([CharacterStudio.ToneChannel])) {$profile.Tone($ch)}
    return ($profile.All.Draft.Value -join ',')+' '+($colors -join ',')
}
$v=[CharacterStudio.FaceVariation]::new()
$f=New-PresetProfile $true
$b=New-PresetProfile $false
$start=Get-PresetFingerprint $f
$lockedEyes=New-PresetProfile $true
$lockedEyes.SetRgb('Eyes',0x624127)
$v.Toggle(3)
$v.Similar($lockedEyes,2)
if ($lockedEyes.Rgb('Eyes') -ne 0x624127) {throw 'eye pin lost in similar variant'}
$v.Toggle(3)
$sections=[Enum]::GetValues([CharacterStudio.PresetSection])
$count=0
foreach ($s in $sections) {
    $n=[CharacterStudio.StudioPresets]::Count($s)
    if ($n -lt 6 -or ($s -in 'Cut','Clothes' -and $n -lt 18)) {throw "few options $s"}
    $names=@{}
    $looks=@{}
    for ($i=0;$i -lt $n;$i++) {
        $title=[CharacterStudio.StudioPresets]::Name($s,$i)
        if (!$title -or $names.ContainsKey($title)) { throw "label $s $i" }
        $names[$title]=1
        if (![CharacterStudio.StudioPresets]::Apply($f,$v,$s,$i)) {throw "unavailable $s $i"}
        $signature=Get-PresetFingerprint $f
        if ($looks.ContainsKey($signature)) {throw "duplicate $s $title"}
        $looks[$signature]=1
        $doc=[CharacterStudio.StudioLook]::Capture($f,'model','Test')
        $target=New-PresetProfile $true
        if (!$doc.Apply($target,'model') -or (Get-PresetFingerprint $target) -ne $signature) {throw "roundtrip $s $i"}
        [void][CharacterStudio.StudioPresets]::Apply($f,$v,$s,$i)
        if ((Get-PresetFingerprint $f) -ne $signature) {throw "accumulated $s $i"}
        if ($signature -ne $start -and (!$f.Undo() -or $f.CanUndo -or (Get-PresetFingerprint $f) -ne $start -or !$f.Redo())) {throw "one step $s $i"}
        $f.Cancel()
        $count++
    }
}
if ($count -lt 192 -or $sections.Count -lt 21) {throw 'coverage'}
if ([CharacterStudio.StudioPresets]::Apply($b,$v,'Beard',1) -or [CharacterStudio.StudioPresets]::Apply($b,$v,'Look',-1) -or
    [CharacterStudio.StudioPresets]::Apply($b,$v,'Nose',0,[float]::NaN) -or $b.CanUndo) {throw 'invalid input'}
$b.Control('bridge').Value=.78
$b.SetRgb('Hair',0xBE572E)
$b.Commit()
$v.Toggle(4)
$v.Toggle(8)
$v.Toggle(14)
if (![CharacterStudio.StudioPresets]::Apply($b,$v,'Look',1) -or $b.Read('bridge') -ne [single]0.78 -or
    $b.Read('height') -ne .5 -or $b.Read('noseWidth') -ne .5 -or $b.Rgb('Hair') -ne 0xBE572E -or
    $b.Rgb('Eyes') -ne -1 -or $b.Read('headWidth') -eq .5) {throw 'locked full look'}
if ([CharacterStudio.StudioPresets]::Apply($b,$v,'Nose',1) -or !$b.Undo() -or $b.CanUndo) {throw 'pin history'}
$v.Toggle(4)
if (![CharacterStudio.StudioPresets]::Apply($b,$v,'Nose',0,1.0)) {throw 'nose'}
$wide=$b.Read('noseWidth')
if ($wide -ge .5 -or $b.Read('headWidth') -ne .5 -or $b.Read('lipsSize') -ne .5) {throw 'isolation'}
[void][CharacterStudio.StudioPresets]::Apply($b,$v,'Nose',0,.5)
if ([Math]::Abs($b.Read('noseWidth') - (.5+$wide)/2) -gt .00001) {throw 'intensity'}
$b.Cancel()
if ($b.Read('bridge') -ne [single]0.78 -or $b.CanUndo) {throw 'cancel'}
"STUDIO_PRESET_CATALOG_OK sections=$($sections.Count) count=$count roundtrip distinct pins history intensity"
