using System;
using System.Windows.Forms;
using RadialWheel;
class ThemeUI {
 [STAThread] static void Main(){
 ConfigManager.TestDirectory=Environment.CurrentDirectory;
 var c=new WheelConfig();c.Hotkey="Alt+Q"; c.HotkeyChosen=true;
 c.EnsureGroup("Custom").Apps.Add(new AppItem("Explorer",Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\explorer.exe"));
 foreach(string style in new[]{"Neon","Light Clean","Calm Dark","Orbital Glass"}){
  using(var w=new SettingsForm(c.Clone(),false,k=>null,(saved,start)=>ConfigManager.Save(saved))){
    w.ShowInTaskbar=false;w.Opacity=0;w.Show();
    foreach(Control box in w.Controls) if(box is ComboBox && box.AccessibleName=="Launcher theme") ((ComboBox)box).SelectedItem=style;
    if(style=="Light Clean")((Button)w.Controls["Appearance"]).PerformClick();
    foreach(Control ctl in w.Controls)if(ctl is Button && ctl.Text=="Save"){((Button)ctl).PerformClick();break;}
  }
  c=ConfigManager.Load();
  if(c.Theme!=style || c.Hotkey!="Alt+Q" || c.TotalApps!=1 || c.LightSettings!=(style!="Neon"))throw new Exception(style);
  Console.WriteLine("PASS Settings Save button and profile reload: "+style);
 }
 }
}
