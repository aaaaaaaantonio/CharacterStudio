$ErrorActionPreference = 'Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/ModelCapabilities.cs"

# Имя века повторяется в разных ветвях, нижней губы нет. Пустая форма объявлена только по имени.
$model = [Forma.ModelCapabilities]::new()
foreach ($bone in 'Head','Hips','LeftUpperLid','LeftUpperLid','RightUpperLid','LipsSuperior') {
    $model.ObserveBone($bone)
}
$model.ObserveMorph('Dilated',$false)
if ($model.Bone('LeftUpperLid') -ne 'Ambiguous') { throw 'Duplicate lid was silently selected' }
if ($model.Bone('LipsInferior') -ne 'Missing') { throw 'Missing lower lip accepted' }
if ($model.Bone('RightUpperLid') -ne 'Available' -or !$model.HasAnchors) { throw 'Unrelated control disabled' }
if ($model.Morph('Dilated') -ne 'Inactive' -or $model.Morph('Unknown') -ne 'Missing') { throw 'Empty morph accepted' }
$model.ObserveMorph('Dilated',$true)
$model.ObserveMorph('Dilated',$false)
if ($model.Morph('Dilated') -ne 'Available') { throw 'Lost working morph on second renderer' }
$model.ObserveBone('Head')
if ($model.HasAnchors) { throw 'Ambiguous anchor accepted' }
$other = [Forma.ModelCapabilities]::new()
$other.ObserveBone('Hips')
if ($other.HasAnchors -or $other.Bone('head') -ne 'Missing') { throw 'No head accepted' }
'MODEL_CAPABILITIES_OK duplicate missing independent morph anchors'
