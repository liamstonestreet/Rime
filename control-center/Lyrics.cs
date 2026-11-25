using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

sealed class LyricLine {public double Seconds;public string Text;}
sealed class LyricsDocument {
 public bool Instrumental;public string Plain;public LyricLine[] Lines=new LyricLine[0];
 public static LyricLine[] Parse(string lrc){var lines=new List<LyricLine>();if(String.IsNullOrEmpty(lrc))return lines.ToArray();var offset=Regex.Match(lrc,@"\[offset:([+-]?\d+)\]",RegexOptions.IgnoreCase);double milliseconds;double shift=offset.Success&&double.TryParse(offset.Groups[1].Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out milliseconds)?Math.Max(-60000,Math.Min(60000,milliseconds))/1000:0;
  const string stamp=@"\[(\d{1,3}):([0-5]\d)(?:[.:](\d{1,3}))?\]";foreach(var raw in lrc.Replace("\r","").Split('\n').Take(2000)){var tags=Regex.Matches(raw,stamp);if(tags.Count==0)continue;string text=Regex.Replace(raw,stamp,"").Trim();foreach(Match tag in tags){double fraction=tag.Groups[3].Success?double.Parse("0."+tag.Groups[3].Value,CultureInfo.InvariantCulture):0;double seconds=int.Parse(tag.Groups[1].Value)*60+int.Parse(tag.Groups[2].Value)+fraction+shift;if(seconds<=7200)lines.Add(new LyricLine{Seconds=Math.Max(0,seconds),Text=text});}}
  return lines.OrderBy(l=>l.Seconds).Take(2000).ToArray();
 }
 public int Active(double seconds){int lo=0,hi=Lines.Length-1,result=-1;while(lo<=hi){int mid=(lo+hi)/2;if(Lines[mid].Seconds<=seconds){result=mid;lo=mid+1;}else hi=mid-1;}return result;}
 public static LyricsDocument FromJson(string json){var data=new JavaScriptSerializer{MaxJsonLength=262144}.Deserialize<Dictionary<string,object>>(json);object value;var result=new LyricsDocument();if(data==null)return result;result.Instrumental=data.TryGetValue("instrumental",out value)&&value is bool&&(bool)value;result.Plain=data.TryGetValue("plainLyrics",out value)?value as string:null;result.Lines=Parse(data.TryGetValue("syncedLyrics",out value)?value as string:null);return result;}
}
sealed class LyricsQuery {
 public string Title,Artist,Album;public double Duration;
 public string Key {get{return (Title??"")+"\n"+(Artist??"")+"\n"+(Album??"")+"\n"+Math.Round(Duration).ToString(CultureInfo.InvariantCulture);}}
 public Uri Url(){string url="https://lrclib.net/api/get?track_name="+Uri.EscapeDataString(Title??"")+"&artist_name="+Uri.EscapeDataString(Artist??"");if(!String.IsNullOrWhiteSpace(Album))url+="&album_name="+Uri.EscapeDataString(Album);if(Duration>=1&&Duration<=3600)url+="&duration="+Math.Round(Duration).ToString(CultureInfo.InvariantCulture);return new Uri(url);}
}
static class LyricsSource {
 static readonly HttpClient client=Create();static readonly SemaphoreSlim serial=new SemaphoreSlim(1,1);static readonly Dictionary<string,LyricsDocument> cache=new Dictionary<string,LyricsDocument>();static DateTime next;
 static HttpClient Create(){var result=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate});result.Timeout=TimeSpan.FromSeconds(12);result.DefaultRequestHeaders.UserAgent.ParseAdd("Rime/1.0 (+https://github.com/liamstonestreet/Rime)");return result;}
 public static async Task<LyricsDocument> Get(LyricsQuery query,CancellationToken token,bool refresh){using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)){timeout.CancelAfter(TimeSpan.FromSeconds(15));return await Fetch(query,timeout.Token,refresh).ConfigureAwait(false);}}
 static async Task<LyricsDocument> Fetch(LyricsQuery query,CancellationToken token,bool refresh){await serial.WaitAsync(token).ConfigureAwait(false);try{LyricsDocument saved;if(!refresh&&cache.TryGetValue(query.Key,out saved))return saved;if(DateTime.UtcNow<next)throw new IOException("Lyrics service is cooling down. Try again shortly.");
  using(var response=await client.GetAsync(query.Url(),HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false)){
   next=DateTime.UtcNow.AddMilliseconds(350);if((int)response.StatusCode==429||(int)response.StatusCode==503){var retry=response.Headers.RetryAfter;double wait=retry!=null&&retry.Delta.HasValue?retry.Delta.Value.TotalSeconds:retry!=null&&retry.Date.HasValue?(retry.Date.Value-DateTimeOffset.UtcNow).TotalSeconds:60;next=DateTime.UtcNow.AddSeconds(Math.Max(1,wait)+2);throw new IOException("Lyrics service is busy. Try again later.");}
   if(response.StatusCode==HttpStatusCode.NotFound){saved=new LyricsDocument();}else{response.EnsureSuccessStatusCode();using(var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))using(var output=new MemoryStream()){var buffer=new byte[8192];int read;while((read=await stream.ReadAsync(buffer,0,buffer.Length,token).ConfigureAwait(false))>0){if(output.Length+read>262144)throw new IOException("Lyrics response was too large.");output.Write(buffer,0,read);}saved=LyricsDocument.FromJson(System.Text.Encoding.UTF8.GetString(output.ToArray()));}}
  }if(cache.Count>=32)cache.Clear();cache[query.Key]=saved;return saved;
 }finally{serial.Release();}}
}
