# Gives the three ways of an update a speed of their own, for the test -update slow; with -cut every answer breaks off after so many KB. Pal4.Unity, GPL-3.0-or-later.
param([int]$port, [string]$speeds, [string]$file, [string]$log, [int]$cut = 0)
$sp = $speeds -split ',' | ForEach-Object { [double]$_ * 1024 }; $all = [IO.File]::ReadAllBytes($file); $l = New-Object Net.HttpListener; $l.Prefixes.Add("http://localhost:$port/"); $l.Start(); $stop = (Get-Date).AddSeconds(75)
while ((Get-Date) -lt $stop) {
  $t = $l.GetContextAsync(); while (-not $t.Wait(200)) { if ((Get-Date) -gt $stop) { exit } }; $c = $t.Result; $n = [int]$c.Request.Url.AbsolutePath.Trim('/'); $from = 0; $r = $c.Request.Headers['Range']; if ($r) { $from = [int]($r -replace '\D+(\d+)-.*', '$1'); $c.Response.StatusCode = 206; $c.Response.AddHeader('Content-Range', "bytes $from-$($all.Length - 1)/$($all.Length)") }
  $c.Response.ContentLength64 = $all.Length - $from; $at = $from; $w = [Diagnostics.Stopwatch]::StartNew()
  try { while ($at -lt $all.Length) { $k = [Math]::Min(16384, $all.Length - $at); $c.Response.OutputStream.Write($all, $at, $k); $at += $k; if ($cut -gt 0 -and $at - $from -ge $cut * 1024) { throw 0 }; $ahead = ($at - $from) / $sp[$n] - $w.Elapsed.TotalSeconds; if ($ahead -gt 0.02) { Start-Sleep -Milliseconds ([int]($ahead * 1000)) } }; $c.Response.Close() } catch { $c.Response.Abort() }
  Add-Content $log "way $n from $from sent $($at - $from) in $($w.Elapsed.TotalSeconds.ToString('0.0')) s"
}
