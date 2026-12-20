$ErrorActionPreference='Stop'
$runtime="$PSScriptRoot/../Runtime"
Add-Type -Path @("$runtime/Dialogue.cs","$runtime/FaceMotion.cs","$runtime/LipSync.cs","$runtime/Conversation.cs")
function Assert-Scene($condition, $message) {
    if (!$condition) { throw $message }
}
Assert-Scene (![CharacterStudio.Conversation]::CanPlay([CharacterStudio.ConversationLine[]]@())) 'Empty conversation offered'
$a=[CharacterStudio.ConversationLine]::new()
$a.speaker='First'
$a.seconds=2
$a.mood='Joy'
$a.response='Surprise'
$a.reactAfter=.75
$b=[CharacterStudio.ConversationLine]::new()
$b.speaker='Second'
$b.seconds=1.5
$b.mood='Surprise'
$b.response='Sadness'
$b.reactAfter=.35
$scene=[CharacterStudio.Conversation]::new([CharacterStudio.ConversationLine[]]@($a,$b))
$start=$scene.StartOf(0)
$next=$scene.StartOf(1)
Assert-Scene ($start -gt 0 -and $next -gt $start+2) 'Need lead and gap'
Assert-Scene (!$scene.At(0).Speaking) 'No speech in lead'
$early=$scene.At($start+.2)
Assert-Scene ($early.Talking('First') -and !$early.Talking('Second')) 'Exclusive speaker'
Assert-Scene ($early.Mood('First') -eq 'Joy' -and $early.Mood('Second') -eq 'Neutral') 'Wait for words'
$reaction=$scene.At($start+.95)
Assert-Scene ($reaction.Mood('Second') -eq 'Surprise' -and $reaction.Nod('Second') -gt 0 -and $reaction.Nod('First') -eq 0) 'Listen and respond'
$gap=$scene.At($next-.01)
Assert-Scene (!$gap.Speaking -and $gap.Mood('Second') -eq 'Surprise') 'Reaction survives gap'
$answer=$scene.At($next+.55)
Assert-Scene ($answer.Index -eq 1 -and $answer.Talking('Second') -and !$answer.Talking('First')) 'Reply'
Assert-Scene ($answer.Mood('First') -eq 'Sadness' -and $answer.Nod('First') -lt 0) 'Reverse roles'
Assert-Scene (!$scene.At($scene.Duration).Speaking -and $scene.At($scene.Duration).Finished) 'End'
$end=$scene.At($scene.Duration)
Assert-Scene ($end.Mood('First') -eq 'Neutral' -and $end.Mood('Second') -eq 'Neutral' -and $end.Nod('First') -eq 0) 'Still emoting after last line'
$tail=$scene.At($scene.Duration-.42)
Assert-Scene ($tail.Mood('First') -eq 'Neutral' -and $tail.Mood('Second') -eq 'Neutral') 'Need time to settle'
Assert-Scene ($scene.At($start+.2).Equals($early)) 'Repeat'
Assert-Scene (!$scene.At([float]::NaN).Speaking) 'Invalid time'
$a.seconds=0
$rejected=$false
try { [void][CharacterStudio.Conversation]::new([CharacterStudio.ConversationLine[]]@($a)) }
catch { $rejected=$true }
Assert-Scene $rejected 'Zero length'
Assert-Scene (![CharacterStudio.Conversation]::CanPlay([CharacterStudio.ConversationLine[]]@($a,$b))) 'Invalid line offered'
$a.seconds=2
$b.cues=@([CharacterStudio.SpeechCue]::new(.1, 'Soft'), [CharacterStudio.SpeechCue]::new(.1, 'Rest'))
Assert-Scene (![CharacterStudio.Conversation]::CanPlay([CharacterStudio.ConversationLine[]]@($a,$b))) 'Duplicate cues offered'
$b.cues=@([CharacterStudio.SpeechCue]::new(.1, 'Soft'), [CharacterStudio.SpeechCue]::new(.2, 'Rest'))
Assert-Scene ([CharacterStudio.Conversation]::CanPlay([CharacterStudio.ConversationLine[]]@($a,$b))) 'Valid dialogue rejected'
Write-Output 'STUDIO_CONVERSATION_TIMING_OK'
$actor=[CharacterStudio.Dialogue]::new()
foreach ($role in 'First','Second') {
    $corner=if($role -eq 'First'){.7}else{.32}
    $base=[CharacterStudio.RestExpression]::Compose([CharacterStudio.ExpressionPose]::new(),.45,.61,$corner)
    foreach ($stop in $false,$true) {
        foreach ($i in 1..40) {$spoken=$actor.Express($answer.Mood($role),.9,.05)}
        $during=[CharacterStudio.RestExpression]::Compose($spoken,.45,.61,$corner)
        Assert-Scene (!$during.Equals($base)) 'No role reaction'
        if ($stop) {$actor.Reset()}
        foreach ($i in 1..40) {$settled=$actor.Express($end.Mood($role),1,.05)}
        $after=[CharacterStudio.RestExpression]::Compose($settled,.45,.61,$corner)
        Assert-Scene ($after.Equals($base)) "Rest after exit $role $stop"
    }
}
'STUDIO_REST_ROLES_OK two roles end cancel'
