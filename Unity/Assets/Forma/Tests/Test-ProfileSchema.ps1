$ErrorActionPreference='Stop'
$r="$PSScriptRoot/../Runtime"
$files='FaceDraft','StudioSettings','Outfit','OutfitSet','StudioLook','SkinLayers','FamilyTraits','FaceVariation','ProfileSchema','StudioPresets','PresetCatalog'
Add-Type -Path ($files | ForEach-Object {"$r/$_.cs"})
$genes=[System.Collections.Generic.Dictionary[string,single]]::new()
$genes['noseWidth']=0.5
$genes['BrowPosition']=0.5
function New-TestProfile([bool]$beard=$false) {
    $face=[Forma.FaceProfile]::new($genes)
    [Forma.StudioSettings]::Attach($face)
    [Forma.Outfit]::Attach($face,$beard)
    return $face
}
$a=New-TestProfile
$b=New-TestProfile
if (!$a.Has('leftNoseWing') -or !$a.Has('rightNoseWing')) { throw 'Independent nose wings missing' }
$old=[Forma.StudioLook]::Capture($a,'one','Base')
if ($old.extensions.id -contains 'noseWings') {throw 'neutral values should remain readable by older v4 clients'}
$a.BeginEdit()
$a.Control('leftNoseWing').Value=.78
$a.EndEdit()
if (!$a.Undo() -or $a.Read('leftNoseWing') -ne .5 -or $a.CanUndo -or !$a.Redo()) {throw 'wing history'}
$saved=[Forma.StudioLook]::Capture($a,'one','One wing')
$wings=$saved.extensions | Where-Object id -ceq 'noseWings'
if ($saved.version -ne 4 -or $wings.version -ne 1 -or ($wings.fields.id -join ',') -cne 'leftNoseWing,rightNoseWing' -or
    !$saved.Apply($b,'one',4) -or $b.Read('leftNoseWing') -ne [single]0.78 -or $b.Read('rightNoseWing') -ne .5 -or
    !$old.Apply($b,'one') -or $b.Read('leftNoseWing') -ne .5 -or !$b.Undo() -or !$b.CanRedo) {throw 'v4 wing migration'}
$wings.fields=@($wings.fields[0])
if ($saved.Apply($b,'one') -or !$b.CanRedo -or !$b.Redo()) {throw 'incomplete wing changed history'}
$pins=[Forma.FaceVariation]::new()
$pins.Toggle(4)
[Forma.FamilyTraits]::GeneratePinned($b,$a,$null,1,123,$pins)
if ($b.Read('leftNoseWing') -ne .5) {throw 'nose lock ignored'}
$pins.Toggle(4)
[Forma.FamilyTraits]::GeneratePinned($b,$a,$null,1,123,$pins)
if ($b.Read('leftNoseWing') -lt .73 -or $b.Read('leftNoseWing') -gt .83) {throw 'inheritance skipped'}
foreach ($profile in $a,(New-TestProfile $true)) {
    $schema=[Forma.ProfileSchema]::Describe($profile,'one')
    if ($schema.ModelId -cne 'one' -or $schema.MeshId -cne 'uma.human3.lod0.v1' -or
        $schema.Fields.Count -ne $profile.All.Count) {throw 'model schema'}
    foreach($trait in $profile.All) {
        $field=$schema.Fields[$trait.Id]
        if (!$field.RegionId -or !$field.Unit -or $field.LockGroup -lt 0 -or $field.LockGroup -gt 17 -or
            $field.Min -gt $field.Default -or $field.Max -lt $field.Default) {throw "metadata $($trait.Id)"}
    }
    $left=$schema.Fields['leftNoseWing']
    if ($left.RegionId -cne 'nose' -or $left.Unit -cne 'normalized' -or $left.Min -ne 0 -or $left.Max -ne 1 -or
        $left.Default -ne .5 -or !$left.Inheritable -or $left.LockGroup -ne 4 -or $left.PartnerId -cne 'rightNoseWing' -or
        $schema.Fields['rightNoseWing'].PartnerId -cne 'leftNoseWing' -or $schema.Fields['restEyes'].Inheritable -or
        $schema.Fields['hairStyle'].Unit -cne 'item' -or $schema.Fields['hairStyle'].Steps -ne 8 -or
        $schema.Fields.ContainsKey('beard') -ne $profile.Has('beard')) {throw 'wing or wardrobe metadata'}
}
if ([Forma.ProfileSchema]::ItemId('hairStyle',5) -cne 'hair.curve-under' -or
    [Forma.ProfileSchema]::ItemId('inner',1) -cne 'inner.top' -or
    [Forma.ProfileSchema]::ItemId('top',9) -or [Forma.ProfileSchema]::ItemId('unknown',1) -or
    [Forma.ProfileSchema]::MaterialId('RightEye') -cne 'iris.right') {throw 'stable resource names'}
'M02_SCHEMA_OK v4 pair undo restore pin inheritance identity metadata'
foreach ($invalid in "one`ntwo",' one','two ') {
    if ([Forma.StudioLook]::Capture($a,$invalid,'Model').ValidHeader) {throw 'ambiguous model ID'}
}
if ([Forma.ProfileSchema]::ValidModels(@('one','one')) -or
    ![Forma.ProfileSchema]::ValidModels(@('one','two'))) {throw 'ambiguous model directory'}
'M02_MODEL_OK invalid IDs and duplicates'
$brows=New-TestProfile
$lash=[Forma.ProfileSchema]::Describe($brows,'one').Fields['lash']
if (![Forma.StudioPresets]::Apply($brows,$pins,'Brows',0) -or $brows.Read('lash') -le 0 -or
    !$brows.Undo()) {throw 'brows fixture'}
$pins.Toggle($lash.LockGroup)
if ([Forma.StudioPresets]::Apply($brows,$pins,'Brows',0) -or $brows.Read('lash') -ne 0 -or
    $lash.Inheritable -or $lash.RegionId -cne 'eyes' -or !$brows.CanRedo) {throw 'lash lock disagrees with Brows preset'}
'M02_PIN_OK lash protected by Brows pin'
