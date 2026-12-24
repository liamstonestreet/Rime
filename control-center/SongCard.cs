using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

/// <summary>A picture of the song to paste into a chat: cover, title, artist and a code that opens it.</summary>
static class SongCard {
 const int Width=1200,Height=440,Edge=50,Cover=340;
 static TextBlock Line(string text,double size,double opacity,bool strong,int lines){return new TextBlock{Text=text??"",FontFamily=new FontFamily("Rubik, Segoe UI"),FontSize=size,Foreground=Brushes.White,Opacity=opacity,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=lines>1?TextWrapping.Wrap:TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,LineHeight=size*1.22,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,MaxHeight=size*1.22*lines+1};}
 /// <summary>Everything is drawn on this PC. Without a link there is no code, and the text gets the room.</summary>
 public static BitmapSource Draw(BitmapSource cover,string title,string artist,string album,string link){
  var root=new Grid{Width=Width,Height=Height,ClipToBounds=true,Background=new SolidColorBrush(Color.FromRgb(38,44,56))};
  if(cover!=null){ // a tiny copy stretched across the card is a soft blur of the cover's colors
   double shrink=6.0/Math.Max(1,Math.Max(cover.PixelWidth,cover.PixelHeight));var tiny=new TransformedBitmap(cover,new ScaleTransform(shrink,shrink));var glow=new Image{Source=tiny,Stretch=Stretch.UniformToFill,Width=Width+240,Height=Height+240,Margin=new Thickness(-120)};RenderOptions.SetBitmapScalingMode(glow,BitmapScalingMode.HighQuality);root.Children.Add(glow);root.Children.Add(new Border{Background=new SolidColorBrush(Color.FromArgb(150,12,15,22))});}
  var row=new Grid{Margin=new Thickness(Edge)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});root.Children.Add(row);
  var face=new Grid{Width=Cover,Height=Cover,Clip=new RectangleGeometry(new Rect(0,0,Cover,Cover),28,28),Background=new SolidColorBrush(Color.FromArgb(40,255,255,255))};
  if(cover!=null){var picture=new Image{Source=cover,Stretch=Stretch.UniformToFill};RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);face.Children.Add(picture);}else face.Children.Add(new TextBlock{Text="\uE8D6",FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=110,Foreground=Brushes.White,Opacity=.6,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});row.Children.Add(face);
  var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(44,0,link==null?0:36,0)};Grid.SetColumn(words,1);words.Children.Add(Line(title,50,1,true,2));if(!String.IsNullOrWhiteSpace(artist)){var by=Line(artist,32,.86,false,1);by.Margin=new Thickness(0,14,0,0);words.Children.Add(by);}if(!String.IsNullOrWhiteSpace(album)){var on=Line(album,25,.62,false,1);on.Margin=new Thickness(0,8,0,0);words.Children.Add(on);}row.Children.Add(words);
  if(link!=null){var code=new QrCode(link).Picture(400);var image=new Image{Source=code,Width=176,Height=176};RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);var side=new StackPanel{VerticalAlignment=VerticalAlignment.Center};side.Children.Add(new Border{Background=Brushes.White,CornerRadius=new CornerRadius(20),Padding=new Thickness(9),Child=image});var hint=Line("Scan to listen",20,.75,false,1);hint.HorizontalAlignment=HorizontalAlignment.Center;hint.Margin=new Thickness(0,14,0,0);side.Children.Add(hint);Grid.SetColumn(side,2);row.Children.Add(side);}
  root.Measure(new Size(Width,Height));root.Arrange(new Rect(0,0,Width,Height));root.UpdateLayout();var shot=new RenderTargetBitmap(Width,Height,96,96,PixelFormats.Pbgra32);shot.Render(root);var flat=new FormatConvertedBitmap(shot,PixelFormats.Bgr24,null,0);flat.Freeze();return flat;
 }
 public static async Task<bool> Copy(BitmapSource picture){for(int attempt=0;attempt<4;attempt++){try{Clipboard.SetImage(picture);return true;}catch(System.Runtime.InteropServices.COMException){}await Task.Delay(60);}return false;}
}
