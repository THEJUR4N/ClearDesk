using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Azul {
static class CaptionInk {
    private sealed class Style { internal Color Fore, Back; }
    private static readonly ConditionalWeakTable<Form,Style> styles=new ConditionalWeakTable<Form,Style>();
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window,int property,ref int value,int bytes);
    private static int ColorRef(Color c){return c.R|(c.G<<8)|(c.B<<16);}
    internal static void Apply(Form form,Color fore,Color back){
        var style=styles.GetValue(form,delegate(Form newForm){
            newForm.HandleCreated+=OnHandle;
            return new Style();
        });
        style.Fore=fore;style.Back=back;
        if(form.IsHandleCreated)OnHandle(form,EventArgs.Empty);
    }
    private static void OnHandle(object sender,EventArgs args){
        var f=sender as Form;Style style;
        if(f==null||f.IsDisposed||!styles.TryGetValue(f,out style))return;
        try{
            int bg=ColorRef(style.Back),fg=ColorRef(style.Fore);
            DwmSetWindowAttribute(f.Handle,35,ref bg,4);
            DwmSetWindowAttribute(f.Handle,36,ref fg,4);
        }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
    }
}}

