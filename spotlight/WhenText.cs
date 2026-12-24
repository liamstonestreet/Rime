using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

/// <summary>Reads the time in "10m pasta", "5pm call mom" or "call mom tomorrow at 9". Pure, so every phrase can be checked.</summary>
static class WhenText {
 const string Length=@"(?:(?<d>\d+)\s*d(?:ays?)?\b\s*)?(?:(?<h>\d+(?:\.\d+)?)\s*h(?:(?:ou)?rs?)?(?=\d|\b)\s*)?(?:(?<m>\d+(?:\.\d+)?)\s*m(?:in(?:ute)?s?)?(?=\d|\b)\s*)?(?:(?<s>\d+)\s*s(?:ec(?:ond)?s?)?\b)?";
 const string Words=@"(?<half>half\s+an\s+hour)|(?<one>an?\s+(?<unit>hour|minute))";
 const string Month=@"(?<month>jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sept?(?:ember)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?)",Number=@"(?<date>\d{1,2})(?:st|nd|rd|th)?";
 const string DayWords=@"(?:on\s+|this\s+)?(?:(?<near>today|tonight|tomorrow|tmrw|tmr)|(?<next>next\s+)?(?<week>sun(?:day)?|mon(?:day)?|tue(?:s(?:day)?)?|wed(?:nesday)?|thu(?:rs?(?:day)?)?|fri(?:day)?|sat(?:urday)?)|"+Month+@"\s+"+Number+"|"+Number+@"\s+"+Month+")";
 const string Clock=@"(?:(?:at\s+)?(?<name>noon|midnight)|(?:(?<at>at)\s+)?(?<hour>\d{1,2})(?::(?<min>\d{2}))?\s*(?<half2>[ap]\.?m\.?)?)";
 const string When=@"(?:(?:"+DayWords+@")(?:,?\s+(?:"+Clock+@"))?|(?:"+Clock+@")(?:,?\s+(?:"+DayWords+@"))?)";
 static readonly RegexOptions options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
 static readonly Regex wholeLength=new Regex("^"+Length+"$",options),wordLength=new Regex("^(?:"+Words+")$",options),whole=new Regex("^"+When+"$",options);

 /// <summary>"10m", "1h30m", "90", "25:00", "1:30:00". A bare number means minutes.</summary>
 public static TimeSpan? Duration(string text,bool bare){
  text=(text??"").Trim();if(text.Length==0)return null;double seconds;int number;
  if(bare&&Int32.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out number))seconds=number*60.0;
  else{var clock=Regex.Match(text,@"^(?:(\d{1,2}):)?(\d{1,3}):([0-5]\d)$");var word=wordLength.Match(text);var match=wholeLength.Match(text);
   if(bare&&clock.Success)seconds=(clock.Groups[1].Success?Int32.Parse(clock.Groups[1].Value)*3600:0)+Int32.Parse(clock.Groups[2].Value)*60+Int32.Parse(clock.Groups[3].Value);
   else if(word.Success)seconds=word.Groups["half"].Success?1800:word.Groups["unit"].Value.ToLowerInvariant()=="hour"?3600:60;
   else if(match.Success)seconds=Part(match,"d")*86400+Part(match,"h")*3600+Part(match,"m")*60+Part(match,"s");else return null;}
  return seconds>=1&&seconds<=366*86400.0?TimeSpan.FromSeconds(Math.Round(seconds)):(TimeSpan?)null;
 }
 static double Part(Match match,string name){double value;return match.Groups[name].Success&&Double.TryParse(match.Groups[name].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out value)?value:0;}
 /// <summary>Splits a timer into its length and its label, with the length first or last.</summary>
 public static bool Timer(string text,out TimeSpan length,out string label){
  length=TimeSpan.Zero;label="";var words=Split(text);
  for(int take=Math.Min(6,words.Length);take>0;take--){var first=Duration(Lead(Join(words,0,take)),true);if(first.HasValue){length=first.Value;label=Tidy(Join(words,take,words.Length-take));return true;}}
  for(int take=Math.Min(6,words.Length-1);take>0;take--){var last=Duration(Lead(Join(words,words.Length-take,take)),true);if(last.HasValue){length=last.Value;label=Tidy(Join(words,0,words.Length-take));return true;}}
  return false;
 }
 /// <summary>Splits a reminder into its moment and what to say. A phrase that names a clock time wins over one that only names a day.</summary>
 public static bool Reminder(string text,DateTime now,out DateTime due,out string label){
  due=now;label="";text=Regex.Replace((text??"").Trim(),@"^me\s+",m=>"",options);var words=Split(text);int best=-1;
  for(int side=0;side<2;side++)for(int take=Math.Min(7,words.Length);take>0;take--){
   int start=side==0?0:words.Length-take;if(side==1&&take==words.Length)continue;DateTime at;bool exact;if(!Moment(Join(words,start,take),now,out at,out exact))continue;
   int score=(exact?100:0)+take*2+(side==0?1:0);if(score<=best)continue;best=score;due=at;label=Tidy(side==0?Join(words,take,words.Length-take):Join(words,0,words.Length-take));
  }return best>=0;
 }
 /// <summary>One time phrase as the next moment it can mean. Something already past today is refused only when "today" was said.</summary>
 public static bool Moment(string text,DateTime now,out DateTime due,out bool exact){
  due=now;exact=true;text=text.Trim();var length=Duration(Lead(text),false);if(length.HasValue){due=now+length.Value;return true;}
  var match=whole.Match(text);if(!match.Success)return false;Func<string,string> part=n=>match.Groups[n].Success?match.Groups[n].Value.ToLowerInvariant():"";
  bool timed=part("hour").Length>0||part("name").Length>0,day=part("near").Length>0||part("week").Length>0||part("month").Length>0;exact=timed;int hour=9,minute=0;bool either=false;
  if(part("name").Length>0)hour=part("name")=="noon"?12:0;
  else if(timed){hour=Int32.Parse(part("hour"));minute=part("min").Length>0?Int32.Parse(part("min")):0;string half=part("half2");if(minute>59||hour>23)return false;
   if(half.Length>0){if(hour<1||hour>12)return false;hour=hour%12+(half[0]=='p'?12:0);}else if(part("min").Length==0&&part("at").Length==0)return false;else either=hour>=1&&hour<=12&&part("hour")[0]!='0';}
  else if(part("near")=="tonight")hour=20;else if(part("near")=="today")return false;
  DateTime date=now.Date;
  if(!day){
   var candidates=(either?new[]{hour%12,hour%12+12}:new[]{hour}).SelectMany(h=>new[]{now.Date.AddHours(h).AddMinutes(minute),now.Date.AddDays(1).AddHours(h).AddMinutes(minute)});due=candidates.Where(c=>c>now).OrderBy(c=>c).First();return true;
  }
  // With a day, "at 3" means the afternoon and "at 9" the morning; "tonight" is always evening.
  if(either)hour=hour%12+(part("near")=="tonight"?(hour==12?0:12):hour<7||hour==12?12:0);bool midnight=part("name")=="midnight";
  if(part("near").Length>0){if(part("near")[1]=='o'&&part("near").StartsWith("tom")||part("near").StartsWith("tm"))date=date.AddDays(1);else if(part("near")=="tonight"&&hour<4||midnight)date=date.AddDays(1);}
  else if(part("week").Length>0){int want=Array.FindIndex(new[]{"sun","mon","tue","wed","thu","fri","sat"},d=>part("week").StartsWith(d)),ahead=(want-(int)now.DayOfWeek+7)%7;if(ahead==0&&(part("next").Length>0||date.AddHours(hour).AddMinutes(minute)<=now))ahead=7;date=date.AddDays(ahead);}
  else{int month=Array.FindIndex(new[]{"jan","feb","mar","apr","may","jun","jul","aug","sep","oct","nov","dec"},m=>part("month").StartsWith(m))+1,number=Int32.Parse(part("date"));bool found=false;for(int year=now.Year;year<=now.Year+4&&!found;year++)if(number>=1&&number<=DateTime.DaysInMonth(year,month)){date=new DateTime(year,month,number);found=date.AddHours(hour).AddMinutes(minute)>now;}if(!found)return false;}
  due=date.AddHours(hour).AddMinutes(minute);return due>now;
 }
 static string[] Split(string text){return (text??"").Split(new[]{' ','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries);}
 static string Join(string[] words,int start,int count){return String.Join(" ",words,start,count);}
 static string Lead(string text){return Regex.Replace(text,@"^(?:in|for)\s+","",options);}
 static string Tidy(string text){text=Regex.Replace(text.Trim(),@"^(?:to|for|that|about)\s+(?=\S)","",options).Trim(' ',',','-');return text.Length>200?text.Substring(0,200):text;}

 public static string Span(TimeSpan span){
  double total=Math.Max(0,span.TotalSeconds);if(total<60)return Math.Ceiling(total)+" sec";int minutes=(int)Math.Round(total/60),days=minutes/1440,hours=minutes/60%24;minutes%=60;if(days>0)return days+(days==1?" day":" days")+(hours>0?" "+hours+" h":"");return hours>0?hours+" h"+(minutes>0?" "+minutes+" min":""):minutes+" min";
 }
 public static string Day(DateTime due,DateTime now){
  int days=(due.Date-now.Date).Days;string time=due.ToString("t",CultureInfo.CurrentCulture),day=days==0?"Today":days==1?"Tomorrow":days==-1?"Yesterday":days>1&&days<7?due.ToString("dddd",CultureInfo.CurrentCulture):due.ToString(due.Year==now.Year?"ddd, MMM d":"MMM d, yyyy",CultureInfo.CurrentCulture);return day+" at "+time;
 }
}
