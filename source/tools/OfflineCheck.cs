using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security;
using System.Security.Permissions;
using RadialWheel;
public class OfflineCheck:MarshalByRefObject {
 static void Require(bool b,string why){if(!b)throw new Exception(why);}
 static void Denied(IPermission permission){
  try{permission.Demand();}catch(SecurityException){return;}
  throw new Exception("Network permission was available");
 }
 public string Run(string folder,string ticket,string phase){
  Denied(new WebPermission(NetworkAccess.Connect,"https://example.invalid/"));
  Denied(new SocketPermission(NetworkAccess.Connect,TransportType.Tcp,"127.0.0.1",443));
  ConfigManager.TestDirectory=folder;
  Pro.Load();
  Require(Pro.Checkout==null && Pro.CanImport,"Merchant");
  bool activated=phase=="reload";
  Require(Pro.Active==activated,"Initial state "+phase);
  string bad=Path.Combine(folder,"altered.orpuff");
  File.WriteAllText(bad,File.ReadAllText(ticket)+"x");
  if(phase=="import")Require(Pro.Import(ticket)&&Pro.Active,"Activation");
  Require(!Pro.Import(bad),"Tamper accepted");
  Require(Pro.Active==(phase!="free"),"Invalid import changed activation");
  using(var dialog=new Upgrade()){
   bool found=false,restore=false;
   foreach(System.Windows.Forms.Control c in dialog.Controls){
    if(c.Text=="Purchases unavailable" && !c.Enabled)found=true;
    if(c.Text=="Activate with a license file" && c.Enabled)restore=true;
    Require(!c.Text.Contains("Pay ₹"),"Checkout action present");
   }
   if(!Pro.Active)Require(found&&restore,"License-only interface");
  }
  using(var wheel=new WheelForm()){
   var blink=typeof(WheelForm).GetMethod("Blink",BindingFlags.NonPublic|BindingFlags.Instance);
   var next=typeof(WheelForm).GetField("nextBlink",BindingFlags.NonPublic|BindingFlags.Instance);
   wheel.SetAnimations(true);
   double t=(double)next.GetValue(wheel)+0.09;
   Require(((double)blink.Invoke(wheel,new object[]{t})>0.99)==Pro.Active,"Cloud activation");
   wheel.SetAnimations(false);
   Require((double)blink.Invoke(wheel,new object[]{t})==0,"Animation preference");
  }
  return "PASS cloud check and "+phase+" managed HTTP/socket permissions denied, Active="+Pro.Active;
 }
 [STAThread] public static void Main(string[] args){
  PermissionSet p=new PermissionSet(PermissionState.None);
  p.AddPermission(new SecurityPermission(PermissionState.Unrestricted));
  p.AddPermission(new FileIOPermission(PermissionState.Unrestricted));
  p.AddPermission(new ReflectionPermission(PermissionState.Unrestricted));
  p.AddPermission(new EnvironmentPermission(PermissionState.Unrestricted));
  p.AddPermission(new KeyContainerPermission(PermissionState.Unrestricted));
  p.AddPermission(new UIPermission(PermissionState.Unrestricted));
  var domain=AppDomain.CreateDomain("Offline",null,new AppDomainSetup{ApplicationBase=AppDomain.CurrentDomain.BaseDirectory},p);
  var instance=(OfflineCheck)domain.CreateInstanceAndUnwrap(typeof(OfflineCheck).Assembly.FullName,"OfflineCheck");
  Console.WriteLine(instance.Run(args[0],args[1],args[2]));
 }
}
