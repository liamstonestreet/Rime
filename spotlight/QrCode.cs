using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

/// <summary>/qr: the code, ready to scan, copy or save.</summary>
sealed class QrWindow:ToolWindow {
 internal QrWindow(string text):base(Glyph.Code,"QR code",372){
  var code=new QrCode(text);var picture=code.Picture(900);var body=new StackPanel();var image=new Image{Source=picture,Stretch=Stretch.Uniform};RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);body.Children.Add(new Border{Background=Brushes.White,CornerRadius=new CornerRadius(10),Padding=new Thickness(6),Child=image});
  var words=Ui.Text(text,12,Paint.Muted);words.TextAlignment=TextAlignment.Center;words.MaxHeight=50;words.TextTrimming=TextTrimming.CharacterEllipsis;words.Margin=new Thickness(0,12,0,0);body.Children.Add(words);Button copy=null;copy=Ui.Button("Copy picture","Primary",()=>{try{Clipboard.SetImage(picture);copy.Content="Copied";}catch{copy.Content="Clipboard is busy";}});
  body.Children.Add(Ui.Footer(Ui.Text("Point a camera at it",11.5,Paint.Muted),Ui.Button("Save\u2026","Button",()=>{var dialog=new Microsoft.Win32.SaveFileDialog{Title="Save QR code",FileName="QR code.png",Filter="PNG picture|*.png"};if(dialog.ShowDialog(this)==true)try{var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(picture));using(var file=File.Create(dialog.FileName))png.Save(file);ToolToast.Show(Glyph.Check,"QR code saved",Path.GetFileName(dialog.FileName),new ToastAction("Show in folder",()=>Ui.Reveal(dialog.FileName)));}catch(Exception e){ToolToast.Show(Glyph.Warning,"Could not save it",e.Message);}}),copy));Step(body);Loaded+=delegate{copy.Focus();};
 }
 public static void Open(string text){try{new QrWindow(text).OpenCentered();}catch(ArgumentException e){ToolToast.Show(Glyph.Warning,"Could not make a QR code",e.Message);}}
}
