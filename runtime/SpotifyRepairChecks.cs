using System;
static class SpotifyRepairChecks {
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static int Main(){try{
  const string hooked="<script src='spicetifyWrapper.js'></script><script src='extensions/rime-media-link.js'></script>";
  Check(!SpotifyRepairState.Healthy("1.3.10.2586","1.3.9.2055.gabc",hooked,true,true),"Stale copied extension must not hide a Spotify update");
  Check(SpotifyRepairState.Healthy("1.3.10.2586","1.3.10.2586.gabc",hooked,true,true),"Healthy patch must not trigger a repair");
  Check(!SpotifyRepairState.Healthy("1.3.10.2586","1.3.10.2586.gabc","<html>vanilla</html>",true,true),"Missing injected hooks must repair even with old extension files present");
  Check(!SpotifyRepairState.Healthy("1.3.10.2586","1.3.10.2586.gabc",hooked,false,true),"Stale/missing extension copy not detected");
  Check(!SpotifyRepairState.Healthy("1.3.10.2586","1.3.10.2586.gabc",hooked,true,false),"Missing extension registration not detected");
  Check(!SpotifyRepairState.Healthy("unknown","",hooked,true,true),"Unknown versions must not count as verified");
  var ini=SpotifyRepairState.Ini("[Setting]\nspotify_path = C:\\Spotify\r\n[AdditionalOptions]\nextensions = marketplace.js|rime-media-link.js\n[Backup]\nversion = 1.3.10.2586.gabc\n[Other]\nversion = ignored");
  Check(ini["Backup/version"]=="1.3.10.2586.gabc"&&ini["extensions"]=="marketplace.js|rime-media-link.js","INI sections/extensions must preserve existing configuration");
  Console.WriteLine("PASS: Spotify update with leftover extension, missing injection/registration, healthy version suffixes, invalid versions and section-aware INI. Pure fixtures only; no Spotify/Spicetify commands executed.");return 0;
 }catch(Exception e){Console.Error.WriteLine("FAIL: "+e.Message);return 1;}}
}
