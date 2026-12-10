# Windows 빌드가 BuildPlayerDataGenerator 단계에서 멈출 때 쓰는 우회 스크립트 (2026-12-10).
# 원인: Bee(bee_backend.exe)가 띄운 cmd.exe가 일시정지(Suspended) 상태로 만들어진 채 다시 시작되지 않는다
#       (스레드 Wait/Suspended, 모듈 0개, 핸들 3개, CPU 0). 그 cmd.exe를 NtResumeProcess로 깨우면 바로 진행된다.
# 사용: 빌드를 시작한 뒤 이 스크립트를 따로 실행해 둔다. 빌드 결과가 적힌 파일($DoneFile)이 생기거나 $Minutes분이 지나면 끝난다.
#   powershell -NoProfile -ExecutionPolicy Bypass -File devscripts\resume_suspended_bee.ps1 -DoneFile <빌드 결과 파일>
param([string]$DoneFile = "", [int]$Minutes = 40)
Add-Type -Namespace W -Name N -MemberDefinition '[DllImport("ntdll.dll")] public static extern int NtResumeProcess(System.IntPtr h);'
$end = (Get-Date).AddMinutes($Minutes)
while ((Get-Date) -lt $end) {
  if ($DoneFile -ne "" -and (Test-Path $DoneFile) -and (Get-Item $DoneFile).Length -gt 0) { "done file present, stopping"; break }
  $bee = @(Get-Process bee_backend -ErrorAction SilentlyContinue | ForEach-Object { $_.Id })
  foreach ($p in Get-CimInstance Win32_Process -Filter "Name='cmd.exe'") {
    if ($bee -notcontains $p.ParentProcessId) { continue }
    $pr = Get-Process -Id $p.ProcessId -ErrorAction SilentlyContinue
    if (-not $pr) { continue }
    $susp = $false
    try { $susp = @($pr.Threads | Where-Object { $_.ThreadState -eq 'Wait' -and $_.WaitReason -eq 'Suspended' }).Count -gt 0 } catch {}
    $age = ((Get-Date) - $pr.StartTime).TotalSeconds
    if ($susp -and $age -gt 3) {
      $r = [W.N]::NtResumeProcess($pr.Handle)
      "{0} resumed cmd pid={1} age={2}s status=0x{3:X}" -f (Get-Date -f HH:mm:ss), $p.ProcessId, [int]$age, $r
    }
  }
  Start-Sleep -Milliseconds 700
}
