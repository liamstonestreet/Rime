# Dot-sourced by install.ps1 -ConfigureTaskbar. Sets up the Windows taskbar to sit out of Rime's way:
#   - on the bottom edge          (StuckRects3 byte 12 = 3)
#   - hidden until you point at it (auto-hide: StuckRects3 byte 8 bit 0, applied live through the shell)
#   - without its slide animation  ("Animations in the taskbar" in Performance Options: TaskbarAnimations = 0,
#                                   and "Fade or slide menus into view", which Windows 11 also uses for it)
# The previous values are saved to a JSON backup, which Restore-RimeTaskbar puts back.
if (-not ('RimeTaskbar' -as [type])) {
  Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class RimeTaskbar {
  [StructLayout(LayoutKind.Sequential)] struct Rect { public int left, top, right, bottom; }
  [StructLayout(LayoutKind.Sequential)] struct AppBarData { public uint size; public IntPtr window; public uint callback; public uint edge; public Rect rect; public IntPtr param; }
  [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint message, ref AppBarData data);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string className, string title);
  // ABM_SETSTATE: Explorer applies auto-hide immediately and saves it itself.
  public static bool SetAutoHide(bool on) {
    var tray = FindWindow("Shell_TrayWnd", null);
    if (tray == IntPtr.Zero) return false;
    var data = new AppBarData { size = (uint)Marshal.SizeOf(typeof(AppBarData)), window = tray, param = (IntPtr)(on ? 1 : 0) };
    SHAppBarMessage(0x0A, ref data);
    return true;
  }
  [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint flags);
  [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint param, IntPtr value, uint flags);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr window, uint message, UIntPtr wParam, string lParam, uint flags, uint timeout, out UIntPtr result);
  // "Fade or slide menus into view" (SPI_GETMENUANIMATION / SPI_SETMENUANIMATION). Setting it through
  // Windows saves it and tells running apps, like the Performance Options dialog does.
  public static bool MenuAnimation {
    get { bool on = false; SystemParametersInfo(0x1002, 0, ref on, 0); return on; }
    set { SystemParametersInfo(0x1003, 0, value ? (IntPtr)1 : IntPtr.Zero, 0x03); }
  }
  // Tells Explorer and other apps that taskbar and visual effect settings changed.
  public static void Broadcast() {
    UIntPtr result;
    SendMessageTimeout((IntPtr)0xFFFF, 0x001A, UIntPtr.Zero, "TraySettings", 0x0002, 3000, out result);
    SendMessageTimeout((IntPtr)0xFFFF, 0x001A, UIntPtr.Zero, "WindowMetrics", 0x0002, 3000, out result);
  }
}
'@
}

$script:RimeStuckRects = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3'
$script:RimeExplorerAdvanced = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'

function Restart-RimeExplorer {
  $session = [Diagnostics.Process]::GetCurrentProcess().SessionId
  Get-Process explorer -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq $session } | Stop-Process -Force
  # Windows normally restarts the shell on its own; start it if it has not come back.
  $deadline = [DateTime]::UtcNow.AddSeconds(6)
  while (-not (Get-Process explorer -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq $session }) -and [DateTime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 250 }
  if (-not (Get-Process explorer -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq $session })) { Start-Process explorer.exe }
  Start-Sleep -Seconds 2
}

function Set-RimeTaskbar([string]$BackupPath) {
  $settings = (Get-ItemProperty $script:RimeStuckRects -Name Settings -ErrorAction SilentlyContinue).Settings
  $animations = (Get-ItemProperty $script:RimeExplorerAdvanced -Name TaskbarAnimations -ErrorAction SilentlyContinue).TaskbarAnimations
  New-Item -ItemType Directory -Force (Split-Path $BackupPath) | Out-Null
  [IO.File]::WriteAllText($BackupPath, (ConvertTo-Json ([pscustomobject]@{
    stuckRects3 = $(if ($settings) { [Convert]::ToBase64String([byte[]]$settings) } else { $null })
    taskbarAnimations = $animations
    menuAnimation = [RimeTaskbar]::MenuAnimation
  })), (New-Object Text.UTF8Encoding $false))

  # Auto-hide first, through the shell: it takes effect right away, and Explorer saves its own state
  # here, so it must happen before the registry edits below rather than overwrite them.
  [void][RimeTaskbar]::SetAutoHide($true)
  Start-Sleep -Milliseconds 300
  $settings = (Get-ItemProperty $script:RimeStuckRects -Name Settings -ErrorAction SilentlyContinue).Settings
  $changes = New-Object System.Collections.ArrayList
  $restart = $false
  if ($settings -and $settings.Length -gt 12) {
    $updated = [byte[]]$settings.Clone()
    $updated[8] = $updated[8] -bor 0x01   # auto-hide
    $updated[12] = 3                      # bottom edge
    if ($settings[12] -ne 3) { [void]$changes.Add('moved to the bottom'); $restart = $true }
    if (($settings[8] -band 0x01) -eq 0) { [void]$changes.Add('auto-hide on') }
    if ($changes.Count) { Set-ItemProperty $script:RimeStuckRects -Name Settings -Value $updated -Type Binary }
  }
  if ($animations -ne 0) {
    Set-ItemProperty $script:RimeExplorerAdvanced -Name TaskbarAnimations -Value 0 -Type DWord
    [void]$changes.Add('animations off'); $restart = $true
  }
  if ([RimeTaskbar]::MenuAnimation) { [RimeTaskbar]::MenuAnimation = $false; [void]$changes.Add('menu fade off') }
  [RimeTaskbar]::Broadcast()
  # Position and animations need Explorer to reload.
  if ($restart) { Restart-RimeExplorer }
  # Explorer can write its previous animation value back as it closes; make sure ours stuck.
  if ((Get-ItemProperty $script:RimeExplorerAdvanced -Name TaskbarAnimations -ErrorAction SilentlyContinue).TaskbarAnimations -ne 0) {
    Set-ItemProperty $script:RimeExplorerAdvanced -Name TaskbarAnimations -Value 0 -Type DWord
    [RimeTaskbar]::Broadcast()
  }
  return @($changes)
}

function Restore-RimeTaskbar([string]$BackupPath) {
  $saved = Get-Content -LiteralPath $BackupPath -Raw | ConvertFrom-Json
  if ($saved.stuckRects3) { Set-ItemProperty $script:RimeStuckRects -Name Settings -Value ([Convert]::FromBase64String($saved.stuckRects3)) -Type Binary }
  if ($null -eq $saved.taskbarAnimations) { Remove-ItemProperty $script:RimeExplorerAdvanced -Name TaskbarAnimations -ErrorAction SilentlyContinue }
  else { Set-ItemProperty $script:RimeExplorerAdvanced -Name TaskbarAnimations -Value ([int]$saved.taskbarAnimations) -Type DWord }
  if ($null -ne $saved.menuAnimation) { [RimeTaskbar]::MenuAnimation = [bool]$saved.menuAnimation }
  Restart-RimeExplorer
}
