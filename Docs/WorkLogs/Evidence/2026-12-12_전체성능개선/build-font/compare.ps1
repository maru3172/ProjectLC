$out = foreach($v in 'before','after'){ foreach($i in 1..6){
  $all = Import-Csv "$v-$i.csv"
  $rows = $all | Select-Object -Skip 3
  $startup = ($all | Select-Object -First 2 | ForEach-Object {[double]$_.ms} | Measure-Object -Sum).Sum
  $runtimeGlyphs = ($rows | Measure-Object addedGlyphs -Sum).Sum
  $ph = @{}
  foreach($p in 'prep','battle-enter','hand','turn','hand-2'){
    $r = @($rows | Where-Object phase -eq $p | ForEach-Object {[double]$_.ms} | Sort-Object -Descending)
    $ph[$p] = $r
  }
  # battle-enter excluding the two scene-load frames (top 2)
  $be = $ph['battle-enter'] | Select-Object -Skip 2
  [pscustomobject]@{
    Run="$v-$i"; StartupMs=[math]::Round($startup,1); RuntimeGlyphs=$runtimeGlyphs
    SceneLoad2Frames=[math]::Round(($ph['battle-enter'] | Select-Object -First 2 | Measure-Object -Sum).Sum,1)
    BattleRestMax=[math]::Round(($be|Measure-Object -Maximum).Maximum,1); BattleRestOver=@($be|?{$_ -gt 16.667}).Count
    HandMax=[math]::Round($ph['hand'][0],1); TurnMax=[math]::Round($ph['turn'][0],1); TurnOver=@($ph['turn']|?{$_ -gt 16.667}).Count
    Hand2Max=[math]::Round($ph['hand-2'][0],1)
    Over16=@($rows|?{[double]$_.ms -gt 16.667}).Count
  }
}}
$out | Format-Table -AutoSize
