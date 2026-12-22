using System;
using System.Windows.Forms;
using Azul;
class UiSmoke {
 [STAThread] static int Main(){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  using(var w=new Window()){w.CreateControl();if(w.Text!="ClearDesk"||w.Visible||w.Controls.Count==0)return 1;}
  Console.WriteLine("PASS: ClearDesk ventana inicial, sin mostrarla.");return 0;
 }
}