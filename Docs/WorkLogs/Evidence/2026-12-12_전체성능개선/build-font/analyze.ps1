param([string[]]$Files)
foreach($f in $Files){
  $rows = Import-Csv $f | Select-Object -Skip 3
  $ms = $rows | ForEach-Object { [double]$_.ms }
  $gl = $rows | Where-Object { [int]$_.addedGlyphs -gt 0 }
  $slow = $rows | Where-Object { [double]$_.ms -gt (1000/60) }
  $sorted = $ms | Sort-Object
  "{0}: frames={1} glyphsEnd={2} glyphFrames={3} addedTotal={4} max={5:F2} over16.7={6} median={7:F2}" -f (Split-Path $f -Leaf),$rows.Count,$rows[-1].glyphs,@($gl).Count,(($gl | Measure-Object addedGlyphs -Sum).Sum),($ms|Measure-Object -Maximum).Maximum,@($slow).Count,$sorted[[int]($sorted.Count/2)]
  "  glyph frames: " + (($gl | ForEach-Object { "{0}#{1}:{2:F1}ms(+{3},add={4:F1})" -f $_.phase,$_.frame,[double]$_.ms,$_.addedGlyphs,[double]$_.fontAddMs }) -join ', ')
  "  slow frames:  " + (($slow | ForEach-Object { "{0}#{1}:{2:F1}ms g+{3}" -f $_.phase,$_.frame,[double]$_.ms,$_.addedGlyphs }) -join ', ')
}
