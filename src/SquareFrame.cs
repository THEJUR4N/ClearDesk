using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace Azul {
// Geometria decorativa original: dos marcos cuadrados concentricos, sin logotipos.
internal static class SquareFrame {
    internal static double Field(double x,double y) {
        if(Double.IsNaN(x)||Double.IsNaN(y))return 1;
        double edge=Math.Max(Math.Abs(x),Math.Abs(y));
        double dist=Math.Min(Math.Abs(edge-.68),Math.Abs(edge-.35));
        return Math.Max(0,Math.Min(1,(dist-.038)/.035));
    }
    internal static void DrawOutline(Graphics g,Pen pen,float radius) {
        if(radius<=0)return;
        foreach(float scale in new[]{.68f,.35f}) {
            float r=radius*scale;
            g.DrawRectangle(pen,-r,-r,2*r,2*r);
        }
    }
    internal static void Draw(Graphics g,int width,int height,Theme theme,double tick,bool header) {
        if(width<2||height<2)return;
        var state=g.Save();
        try {
            g.SetClip(new Rectangle(0,0,width,height),CombineMode.Intersect);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float radius=Math.Min(width*(header?.43f:.45f),height*.64f)*(float)(1+.04*Math.Sin(tick*.8));
            g.TranslateTransform(width*.53f,height*.5f);g.RotateTransform((float)(tick*8));
            Color ink=Effects.Mix(theme.Accent,theme.Dark||header?Color.White:Color.Black,.35);
            using(var shadow=new Pen(Color.FromArgb(35,ink),Math.Max(3,radius*.09f)))
            using(var body=new Pen(Color.FromArgb(160,ink),Math.Max(1,radius*.026f))) {
                DrawOutline(g,shadow,radius); DrawOutline(g,body,radius);
            }
        } finally {g.Restore(state);}
    }
}
}
