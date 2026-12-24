using System;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

/// <summary>/mictest: record five seconds of the microphone and hear them back. Control Center does the audio, so its Mic test button and this window share one test.</summary>
sealed class MicTestWindow:ToolWindow {
 static MicTestWindow open;readonly CancellationTokenSource closed=new CancellationTokenSource();
 readonly TextBlock headline=Ui.Text("Starting the microphone\u2026",17,Paint.Bright,true),detail=Ui.Text(" ",12.5,Paint.Muted);readonly Border fill=new Border{CornerRadius=new CornerRadius(4),Background=Paint.Accent,HorizontalAlignment=HorizontalAlignment.Left,Width=0};readonly Grid meter=new Grid{Height=8,Margin=new Thickness(0,16,0,0)};readonly Button action;string stage="wait";bool again=true,stopping;
 internal MicTestWindow():base(Glyph.Mic,"Mic test",360){
  var body=new StackPanel();body.Children.Add(headline);detail.Margin=new Thickness(0,5,0,0);body.Children.Add(detail);meter.Children.Add(new Border{CornerRadius=new CornerRadius(4),Background=Paint.Track,Opacity=.6});meter.Children.Add(fill);body.Children.Add(meter);
  action=Ui.Button("Stop","Button",Press);body.Children.Add(Ui.Footer(Ui.Text("Nothing is saved",11.5,Paint.Muted),action));Body.Content=body;Primary=Press;Closed+=delegate{if(open==this)open=null;closed.Cancel();};
 }
 void Press(){if(stage=="done"||stage=="idle"){again=true;Show("wait",MicTestSeconds,0,"");}else stopping=true;}
 const int MicTestSeconds=5;
 internal void Show(string now,int left,int level,string message){stage=now;bool over=now=="done"||now=="idle";
  headline.Text=now=="speak"?"Say something\u2026 "+left:now=="play"?"This is how you sound":now=="done"?message:now=="idle"?"Stopped":"Starting the microphone\u2026";
  detail.Text=now=="speak"?"You'll hear it back in a moment. Music is paused.":now=="play"?"Playing your recording":over?"Test again after changing your microphone or its volume.":"One moment";
  meter.Visibility=over?Visibility.Collapsed:Visibility.Visible;fill.Width=Math.Max(0,Math.Min(1,Math.Sqrt(level/100.0)))*Math.Max(0,meter.ActualWidth);action.Content=over?"Test again":"Stop";System.Windows.Automation.AutomationProperties.SetName(action,(string)action.Content);}
 internal static bool Read(string reply,out string now,out int left,out int level,out string message){now=message="";left=level=0;if(reply==null||!reply.StartsWith("{\"type\":\"mic-test\"",StringComparison.Ordinal))return false;try{var data=(Dictionary<string,object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(reply);now=(string)data["stage"];left=Convert.ToInt32(data["left"]);level=Convert.ToInt32(data["level"]);message=(string)data["message"];return true;}catch(Exception){return false;}}
 async void Follow(){
  using(var socket=new ClientWebSocket())try{socket.Options.Proxy=null;using(var limit=CancellationTokenSource.CreateLinkedTokenSource(closed.Token)){limit.CancelAfter(4000);await socket.ConnectAsync(new Uri("ws://127.0.0.1:6138/"+BridgeTokens.Center),limit.Token);}
   while(!closed.IsCancellationRequested){
    if(!again&&!stopping&&(stage=="done"||stage=="idle")){await Task.Delay(100,closed.Token);continue;}
    var ask=again?"start":stopping?"stop":"status";again=stopping=false;string now,message;int left,level;await Ask(socket,ask);if(!Read(answer,out now,out left,out level,out message))throw new InvalidOperationException();
    // Control Center clears its own finished message; keep ours on screen.
    if(ask!="stop"&&!(now=="idle"&&stage=="done"))Show(now,left,level,message);await Task.Delay(60,closed.Token);}
  }catch(Exception){if(!closed.IsCancellationRequested){Show("done",0,0,"Control Center is not running");detail.Text="Open it, then run /mictest again.";action.Visibility=Visibility.Collapsed;}}
  finally{if(socket.State==WebSocketState.Open)try{using(var limit=new CancellationTokenSource(1500))socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes("mic-test:stop")),WebSocketMessageType.Text,true,limit.Token).Wait(1500);}catch(Exception){}}
 }
 string answer;
 // Other news shares the connection, so skip what is not an answer.
 async Task Ask(ClientWebSocket socket,string ask){answer=null;using(var limit=CancellationTokenSource.CreateLinkedTokenSource(closed.Token)){limit.CancelAfter(4000);await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes("mic-test:"+ask)),WebSocketMessageType.Text,true,limit.Token);var buffer=new byte[16384];
   while(true)using(var text=new MemoryStream()){WebSocketReceiveResult part;do{part=await socket.ReceiveAsync(new ArraySegment<byte>(buffer),limit.Token);if(part.MessageType==WebSocketMessageType.Close)throw new WebSocketException();text.Write(buffer,0,part.Count);}while(!part.EndOfMessage);var reply=Encoding.UTF8.GetString(text.ToArray());if(reply.StartsWith("{\"type\":\"mic-test\"",StringComparison.Ordinal)){answer=reply;return;}if(reply=="{\"ok\":false}")throw new InvalidOperationException();}}}
 public static void Open(){if(open!=null){open.Activate();return;}open=new MicTestWindow();open.OpenCentered();open.Follow();}
}
