using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

/// <summary>What yt-dlp reports about a link, reduced to what the window shows.</summary>
sealed class VideoInfo {
 public string Title="",Channel="",Picture;public double Duration;public bool Live,Playlist;public int Count;
 public sealed class Stream {public int Height;public double Bytes;public string Ext="";public bool Video,Audio;public string Codec="";}
 public readonly List<Stream> Streams=new List<Stream>();
 static object Get(IDictionary<string,object> map,string key){object value;return map!=null&&map.TryGetValue(key,out value)?value:null;}
 static double Number(object value){try{return value==null?0:Convert.ToDouble(value,CultureInfo.InvariantCulture);}catch{return 0;}}
 public static VideoInfo Parse(string json){
  var map=new JavaScriptSerializer{MaxJsonLength=Int32.MaxValue,RecursionLimit=200}.Deserialize<Dictionary<string,object>>(json);if(map==null)throw new ToolException("No video was found at this link.");
  var info=new VideoInfo{Title=Convert.ToString(Get(map,"title")),Channel=Convert.ToString(Get(map,"channel")??Get(map,"uploader")??Get(map,"extractor_key")),Duration=Number(Get(map,"duration")),Live=Get(map,"is_live") as bool?==true};
  var entries=Get(map,"entries") as IEnumerable;if(entries!=null&&!(entries is string)){info.Playlist=true;info.Count=entries.Cast<object>().Count();}
  double best=0;var pictures=Get(map,"thumbnails") as IEnumerable;if(pictures!=null)foreach(var item in pictures.OfType<Dictionary<string,object>>()){var url=Convert.ToString(Get(item,"url"));double width=Number(Get(item,"width"));if(url.StartsWith("https://")&&!url.Contains(".webp")&&width<=800&&width>=best){best=width;info.Picture=url;}}
  if(info.Picture==null){var one=Convert.ToString(Get(map,"thumbnail"));if(one.StartsWith("https://"))info.Picture=one;}
  var formats=Get(map,"formats") as IEnumerable;if(formats!=null)foreach(var f in formats.OfType<Dictionary<string,object>>()){
   string video=Convert.ToString(Get(f,"vcodec")),audio=Convert.ToString(Get(f,"acodec"));var stream=new Stream{Ext=Convert.ToString(Get(f,"ext")),Video=video!="none"&&(video.Length>0||Number(Get(f,"height"))>0),Audio=audio!="none"&&audio.Length>0,Codec=video,Height=(int)Number(Get(f,"height"))};
   // yt-dlp names a portrait video's quality by its short side, as YouTube does.
   int side=(int)Number(Get(f,"width"));if(stream.Height>0&&side>0&&side<stream.Height)stream.Height=side;
   stream.Bytes=Number(Get(f,"filesize"));if(stream.Bytes<=0)stream.Bytes=Number(Get(f,"filesize_approx"));if(stream.Bytes<=0)stream.Bytes=Number(Get(f,"tbr"))*125*info.Duration;if(stream.Video||stream.Audio)info.Streams.Add(stream);}
  return info;
 }
 static readonly int[] steps={4320,2160,1440,1080,720,480,360,240,144};
 /// <summary>The qualities this video really has, best first, as the usual names.</summary>
 public int[] Heights(){var have=Streams.Where(s=>s.Video&&s.Height>0).Select(s=>steps.OrderBy(step=>Math.Abs(step-s.Height)).First()).Distinct().OrderByDescending(h=>h).ToArray();var useful=have.Where(h=>h>=360).ToArray();return useful.Length>0?useful:have;}
}

/// <summary>Turns the window's choices into yt-dlp arguments. Pure, so the checks can cover every format.</summary>
sealed class VideoPlan {
 public static readonly string[] VideoFormats={"mp4","mkv","webm"},AudioFormats={"mp3","m4a","wav","flac","opus"},AudioQualities={"best","320","192","128"};
 public string Url,Folder,Temp,Format="mp4",AudioQuality="best";public int Height;public bool Subtitles,Details,Thumbnail,SkipSponsors,Playlist;public double? Start,End;
 public bool Audio {get{return AudioFormats.Contains(Format);}}
 public static bool Lossless(string format){return format=="wav"||format=="flac";}
 public static string Label(string format){return format=="webm"?"WebM":format=="opus"?"Opus":format.ToUpperInvariant();}
 public bool Trimmed {get{return Start.HasValue||End.HasValue;}}
 /// <summary>"1:23", "1:02:03", "83" or "1m23s" as seconds; null when it is not a time.</summary>
 public static double? Time(string text){text=(text??"").Trim().ToLowerInvariant();if(text.Length==0)return null;double seconds;
  if(Regex.IsMatch(text,@"^\d+(\.\d+)?$"))return Double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out seconds)?seconds:(double?)null;
  var clock=Regex.Match(text,@"^(?:(\d{1,2}):)?(\d{1,2}):(\d{2}(?:\.\d+)?)$");if(clock.Success)return (clock.Groups[1].Success?Int32.Parse(clock.Groups[1].Value)*3600:0)+Int32.Parse(clock.Groups[2].Value)*60+Double.Parse(clock.Groups[3].Value,CultureInfo.InvariantCulture);
  var words=Regex.Match(text,@"^(?:(\d+)h)?\s*(?:(\d+)m)?\s*(?:(\d+)s?)?$");return words.Success?(words.Groups[1].Success?Int32.Parse(words.Groups[1].Value)*3600:0)+(words.Groups[2].Success?Int32.Parse(words.Groups[2].Value)*60:0)+(words.Groups[3].Success?Int32.Parse(words.Groups[3].Value):0):(double?)null;}
 static string Seconds(double value){return value.ToString("0.###",CultureInfo.InvariantCulture);}
 public List<string> Arguments(string ffmpeg){
  var a=new List<string>{"--ignore-config","--no-warnings","--newline","--progress","--windows-filenames","--no-mtime","--encoding","utf-8","--ffmpeg-location",System.IO.Path.GetDirectoryName(ffmpeg),Playlist?"--yes-playlist":"--no-playlist",
   "--progress-template","download:RIME|%(progress.status)s|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s|%(info.playlist_index)s|%(info.n_entries)s|%(info.vcodec)s",
   "--progress-template","postprocess:RIMESTEP|%(progress.status)s|%(progress.postprocessor)s","--print","after_move:RIMEFILE|%(filepath)j"};
  if(Audio){
   a.AddRange(new[]{"-f",Format=="m4a"?"ba[ext=m4a]/ba/b":Format=="opus"?"ba[acodec^=opus]/ba/b":"ba/b","-x","--audio-format",Format});
   if(!Lossless(Format))a.AddRange(new[]{"--audio-quality",AudioQuality=="best"?"0":AudioQuality+"K"});
  }else{
   // MP4 prefers H.264 and AAC, which every player and editor opens; taller pictures only exist in newer codecs.
   string size=Height>0?"res:"+Height:"res";a.AddRange(new[]{"-f",Format=="webm"?"bv*[ext=webm]+ba[ext=webm]/b[ext=webm]/bv*+ba/b":"bv*+ba/b","-S",Format=="mp4"?size+",vcodec:h264,acodec:aac":size,"--merge-output-format",Format=="webm"?"webm/mkv":Format});if(Format!="webm")a.AddRange(new[]{"--remux-video",Format});
  }
  if(Trimmed){a.AddRange(new[]{"--download-sections","*"+Seconds(Start??0)+"-"+(End.HasValue?Seconds(End.Value):"inf"),"--force-keyframes-at-cuts"});}
  if(Subtitles&&!Audio)a.AddRange(new[]{"--write-subs","--write-auto-subs","--sub-langs","en,en-US,en-GB,en-orig","--embed-subs"});
  if(Details)a.AddRange(new[]{"--embed-metadata","--embed-chapters"});if(Thumbnail&&Format!="wav"&&Format!="webm")a.AddRange(new[]{"--embed-thumbnail","--convert-thumbnails","jpg"});
  if(SkipSponsors&&!Trimmed)a.AddRange(new[]{"--sponsorblock-remove","sponsor,selfpromo,interaction"});
  string suffix=Audio?"":" [%(height)sp]";if(Trimmed)suffix+=" (clip "+Seconds(Start??0)+"-"+(End.HasValue?Seconds(End.Value):"end")+")";
  // Unfinished pieces stay in a temporary folder, so a cancelled download leaves nothing in yours.
  if(Temp!=null)a.AddRange(new[]{"-P","temp:"+Temp});a.AddRange(new[]{"-P","home:"+Folder,"-o",(Playlist?"%(playlist_title).100B/%(playlist_index)03d - ":"")+"%(title).150B"+suffix+".%(ext)s","--",Url});return a;
 }
 /// <summary>A rough size from the streams yt-dlp would pick; 0 when unknown.</summary>
 public double Estimate(VideoInfo info){
  if(info==null||info.Playlist||info.Streams.Count==0||info.Duration<=0)return 0;double part=Trimmed?Math.Max(0,Math.Min(1,((End??info.Duration)-(Start??0))/info.Duration)):1;
  if(Format=="wav")return info.Duration*192000*part;if(Format=="flac")return info.Duration*110000*part;if(Format=="mp3"||Audio&&AudioQuality!="best")return info.Duration*(AudioQuality=="best"?245:Int32.Parse(AudioQuality))*125*part;
  var sounds=info.Streams.Where(s=>s.Audio&&!s.Video).ToArray();double sound=sounds.Length==0?0:(Format=="mp4"||Format=="m4a"?sounds.Where(s=>s.Ext=="m4a").DefaultIfEmpty(sounds[0]):Format=="webm"?sounds.Where(s=>s.Ext=="webm").DefaultIfEmpty(sounds[0]):sounds).Max(s=>s.Bytes);if(Audio)return sound*part;
  var pictures=info.Streams.Where(s=>s.Video&&(Height==0||s.Height<=Height*1.1)&&(Format!="webm"||s.Ext=="webm")).ToArray();if(pictures.Length==0)return 0;int tallest=pictures.Max(s=>s.Height);var same=pictures.Where(s=>s.Height==tallest).ToArray();if(Format=="mp4"&&same.Any(s=>s.Codec.StartsWith("avc")))same=same.Where(s=>s.Codec.StartsWith("avc")).ToArray();
  var pick=same.OrderByDescending(s=>s.Bytes).First();return (pick.Bytes+(pick.Audio?0:sound))*part;
 }
 /// <summary>yt-dlp's last error in plain words, and whether updating it is worth offering.</summary>
 public static string Explain(string errors,out bool update){
  update=false;var line=(errors??"").Split('\n').Select(l=>l.Trim()).LastOrDefault(l=>l.StartsWith("ERROR:"))??"";string all=(line.Length>0?line:errors??"").ToLowerInvariant();
  if(all.Contains("not a bot")||all.Contains("http error 429")){update=true;return "The site is asking for a sign-in check. Wait a few minutes and try again, or update yt-dlp.";}
  if(all.Contains("private video"))return "This video is private.";if(all.Contains("confirm your age")||all.Contains("age-restricted"))return "This video needs a signed-in account to confirm your age.";if(all.Contains("members-only")||all.Contains("join this channel"))return "This video is for channel members only.";
  if(all.Contains("not available in your country")||all.Contains("geo"))return "This video is not available in your country.";if(all.Contains("drm"))return "This video is copy-protected, so it can't be downloaded.";if(all.Contains("video unavailable")||all.Contains("has been removed"))return "This video is no longer available.";
  if(all.Contains("unsupported url")||all.Contains("no video"))return "No video was found on this page. Try the video's own link.";if(all.Contains("getaddrinfo")||all.Contains("timed out")||all.Contains("failed to resolve")||all.Contains("unable to connect"))return "Could not reach the site. Check your connection and try again.";
  if(all.Contains("no space left"))return "The drive is full.";if(all.Contains("http error 403")||all.Contains("unable to extract")||all.Contains("signature")||all.Contains("requested format is not available")){update=true;return "The site has changed since this version of yt-dlp. Updating it usually fixes this.";}
  update=true;var text=Regex.Replace(line,@"^ERROR:\s*(\[[^\]]+\]\s*)?([\w-]{6,}:\s*)?","").Trim();return text.Length>0?(text.Length>180?text.Substring(0,180)+"\u2026":text):"The download could not finish. Try again, or update yt-dlp.";
 }
}

/// <summary>Reads yt-dlp's progress lines. Video and audio arrive as two downloads, so both share one bar.</summary>
sealed class VideoProgress {
 public double Value=-1,Speed,Left;public string Stage="Starting\u2026",File;public readonly List<string> Files=new List<string>();readonly bool audio;int part;bool ended;int item=1,items=1;double top;
 public VideoProgress(bool audio){this.audio=audio;}
 static double Number(string text){double value;return Double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out value)?value:0;}
 public bool Read(string line){
  if(line.StartsWith("RIMEFILE|")){try{File=new JavaScriptSerializer().Deserialize<string>(line.Substring(9));Files.Add(File);}catch{}return true;}
  if(line.StartsWith("RIMESTEP|")){var step=line.Split('|');if(step.Length>2&&step[1]=="started"){Stage=Step(step[2]);if(items==1)Value=1;Speed=Left=0;}return true;}
  if(!line.StartsWith("RIME|"))return false;var p=line.Split('|');if(p.Length<10)return true;
  int index=(int)Number(p[7]),count=(int)Number(p[8]);if(index>0&&index!=item){item=index;part=0;top=0;ended=false;}if(count>1)items=count;
  if(ended&&p[1]=="downloading"){ended=false;part++;}double total=Number(p[3]);if(total<=0)total=Number(p[4]);double done=Number(p[2]),share=p[1]=="finished"?1:total>0?Math.Min(1,done/total):0;if(p[1]=="finished")ended=true;
  Speed=Number(p[5]);Left=Number(p[6]);bool sound=p[9]=="none";double here=audio?share:sound||part>0?.88+.12*share:.88*share;top=Math.Max(top,here);Value=items>1?(item-1+top)/items:top;
  Stage=(items>1?item+" of "+items+"  \u00b7  ":"")+(audio?"Downloading audio":sound?"Downloading sound":"Downloading video");return true;
 }
 static string Step(string name){switch(name){case "Merger":return "Joining video and sound\u2026";case "ExtractAudio":return "Converting audio\u2026";case "VideoRemuxer":case "VideoConvertor":return "Finishing the file\u2026";case "EmbedThumbnail":case "ThumbnailsConvertor":return "Adding the picture\u2026";case "EmbedSubtitle":return "Adding subtitles\u2026";case "SponsorBlock":case "ModifyChapters":return "Removing sponsor segments\u2026";case "MoveFiles":return "Saving\u2026";default:return "Finishing\u2026";}}
}
