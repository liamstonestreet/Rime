# Dot-sourced by install.ps1. Detects the user's default web browser from Windows' own
# registration, so the bar's browser player, its icon and workspace defaults follow it.
if (-not ('RimeShellInfo' -as [type])) {
  Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
public static class RimeShellInfo {
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
  struct FileInfo { public IntPtr icon; public int index; public uint attributes;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string display;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }
  [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHParseDisplayName(string name, IntPtr context, out IntPtr pidl, uint flags, out uint attributes);
  [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(IntPtr pidl, uint attributes, ref FileInfo info, uint size, uint flags);
  [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int SHLoadIndirectString(string source, StringBuilder output, int size, IntPtr reserved);
  [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
  [DllImport("ole32.dll")] static extern void CoTaskMemFree(IntPtr memory);
  // Large (32 px) icon of a Start menu app (shell:AppsFolder\<AppID>), as a PNG data URL.
  public static string AppIconDataUrl(string appId) {
    IntPtr pidl; uint attributes;
    if (String.IsNullOrEmpty(appId) || SHParseDisplayName("shell:AppsFolder\\" + appId, IntPtr.Zero, out pidl, 0, out attributes) != 0) return "";
    try {
      var info = new FileInfo();
      SHGetFileInfo(pidl, 0, ref info, (uint)Marshal.SizeOf(typeof(FileInfo)), 0x100 | 0x8); // SHGFI_ICON | SHGFI_PIDL, large icon
      if (info.icon == IntPtr.Zero) return "";
      try { using (var icon = Icon.FromHandle(info.icon)) return ToDataUrl(icon.ToBitmap()); }
      finally { DestroyIcon(info.icon); }
    } finally { CoTaskMemFree(pidl); }
  }
  public static string ExeIconDataUrl(string path) {
    try { using (var icon = Icon.ExtractAssociatedIcon(path)) return icon == null ? "" : ToDataUrl(icon.ToBitmap()); } catch { return ""; }
  }
  static string ToDataUrl(Bitmap bitmap) {
    using (bitmap) using (var stream = new System.IO.MemoryStream()) {
      bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
      return "data:image/png;base64," + Convert.ToBase64String(stream.ToArray());
    }
  }
  // Resolves "@{Package?ms-resource://...}" and "@dll,-123" names; returns plain text unchanged.
  public static string Indirect(string text) {
    if (String.IsNullOrEmpty(text) || !text.StartsWith("@")) return text;
    var output = new StringBuilder(512);
    return SHLoadIndirectString(text, output, output.Capacity, IntPtr.Zero) == 0 ? output.ToString() : "";
  }
}
'@
}

function ConvertTo-RimeRegexLiteral([string]$text) {
  # Escape only regex metacharacters, so the pattern works in .NET and JavaScript alike.
  -join ($text.ToCharArray() | ForEach-Object { if ('\^$.*+?()[]{}|/'.Contains([string]$_)) { '\' + $_ } else { [string]$_ } })
}

function Get-RimeDefaultBrowser {
  $choice = $null
  foreach ($scheme in 'https', 'http') {
    $choice = (Get-ItemProperty "HKCU:\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\$scheme\UserChoice" -ErrorAction SilentlyContinue).ProgId
    if ($choice) { break }
  }
  if (-not $choice) { return $null }
  $classes = "Registry::HKEY_CLASSES_ROOT\$choice"
  $application = Get-ItemProperty "$classes\Application" -ErrorAction SilentlyContinue
  $command = [string](Get-ItemProperty "$classes\shell\open\command" -ErrorAction SilentlyContinue).'(default)'
  $exe = if ($command -match '^\s*"([^"]+)"') { $Matches[1] } elseif ($command -match '^\s*(\S+\.exe)') { $Matches[1] } else { $null }
  $appId = [string]$application.AppUserModelId
  $name = [RimeShellInfo]::Indirect([string]$application.ApplicationName)
  $start = @(Get-StartApps)
  if (-not $appId -and $exe) { $appId = ($start | Where-Object { $_.AppID -ieq $exe } | Select-Object -First 1).AppID }
  if (-not $name -and $appId) { $name = ($start | Where-Object { $_.AppID -eq $appId } | Select-Object -First 1).Name }
  if (-not $name -and $exe -and (Test-Path -LiteralPath $exe)) { $name = (Get-Item -LiteralPath $exe).VersionInfo.ProductName }
  if (-not $name -and $exe) { $name = [IO.Path]::GetFileNameWithoutExtension($exe) }
  if (-not $name) { return $null }
  $process = if ($exe) { [IO.Path]::GetFileNameWithoutExtension($exe) } else { $null }

  # Windows names a browser's media session after its AppUserModelID. Chromium browsers may use a
  # different suffix per profile (Helium.ABC / Helium.XYZ), so also accept the browser's name as a prefix.
  $alternatives = New-Object System.Collections.ArrayList
  if ($appId) { [void]$alternatives.Add((ConvertTo-RimeRegexLiteral ($appId -split '!')[0])) }
  $token = ($name -replace '[^A-Za-z0-9]', '')
  if ($token) { [void]$alternatives.Add((ConvertTo-RimeRegexLiteral $token)) }
  $pattern = '^(?:' + (($alternatives | Select-Object -Unique) -join '|') + ')(?:[._!]|$)'

  $icon = if ($appId) { [RimeShellInfo]::AppIconDataUrl($appId) } else { '' }
  if (-not $icon -and $exe) { $icon = [RimeShellInfo]::ExeIconDataUrl($exe) }
  [pscustomobject]@{ name = $name; appId = $appId; exe = $exe; process = $process; sessionPattern = $pattern; icon = $icon; progId = $choice }
}
