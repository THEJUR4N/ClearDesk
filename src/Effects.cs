using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Azul {
static class Effects {
    internal const int None=21, SquareRings=22;
    public static readonly string[] Names={"Bucle de líneas","Binario horizontal","Lluvia binaria","Circuitos","Radar","Órbitas","Espiral","Constelaciones","Lluvia diagonal","Burbujas","Estrellas fugaces","Panal","Retícula digital","Horizonte retro","Ondas concéntricas","Pulso de audio","Doble hélice","Topografía","Marea de puntos","Prismas","Galaxia espiral","Ninguno","Marcos concéntricos"};
    public static Color Mix(Color first,Color last,double part){return Color.FromArgb((int)(first.R+(last.R-first.R)*part),(int)(first.G+(last.G-first.G)*part),(int)(first.B+(last.B-first.B)*part));}
    public static Color TextOn(Color color){
        Func<int,double> linear=value=>value<=10?value/3294.6:Math.Pow((value/255.0+.055)/1.055,2.4);
        return .2126*linear(color.R)+.7152*linear(color.G)+.0722*linear(color.B)>.179?Color.Black:Color.White;
    }
    public static void Draw(Graphics graph,int width,int height,Theme theme,double tick,bool header,bool drawEffect=true){
        if(width<2||height<2)return;
        bool dark=header||theme.Dark;
        Color baseColor=dark?Color.FromArgb(12,18,29):Color.FromArgb(241,245,250);
        Color accent=theme.Accent;
        if(header || !theme.Gradient.Draw(graph,width,height,theme,false,tick,theme.Motion?theme.GradientAnimation:null))using(var gradient=new LinearGradientBrush(new Rectangle(0,0,width,height),baseColor,Mix(baseColor,accent,dark?.27:.17),15f))graph.FillRectangle(gradient,0,0,width,height);
        if(!drawEffect||theme.Effect==None)return;
        if(theme.Effect==20){Galaxy.Draw(graph,width,height,theme,tick,header);return;}
        if(theme.Effect==SquareRings){SquareFrame.Draw(graph,width,height,theme,tick,header);return;}
        graph.SmoothingMode=SmoothingMode.AntiAlias;
        Color ink=Mix(accent,dark?Color.White:Color.Black,dark?.30:.28);
        using(var pen=new Pen(Color.FromArgb(132,ink),1.5f))
        using(var brush=new SolidBrush(Color.FromArgb(155,ink))){
            float time=(float)tick;int mode=theme.Effect;
            if(mode==1||mode==2){
                int stride=mode==1?84:40;
                for(int col=-1;col<=width/stride+1;col++)for(int row=-1;row<=height/32+1;row++){
                    int bits=Math.Abs(col*37+row*23)%16;
                    graph.DrawString(mode==1?Convert.ToString(bits,2).PadLeft(4,'0'):((bits%2).ToString()),SystemFonts.DefaultFont,brush,col*stride+(mode==1?(time*26)%stride:0),row*32+(mode==2?(time*28+Math.Abs(col)*9)%32:0));}
            }else if(mode==3||mode==11||mode==12||mode==18){
                for(int row=-1;row<=height/45+1;row++)for(int col=-1;col<=width/70+1;col++){
                    float left=col*70+(row%2)*25,top=row*45;
                    if(mode==3){graph.DrawLines(pen,new[]{new PointF(left,top),new PointF(left+22,top),new PointF(left+36,top+14),new PointF(left+69,top+14)});graph.FillEllipse(brush,left+(time*16)%32+36,top+11,6,6);}
                    if(mode==11){var poly=new PointF[6];for(int side=0;side<6;side++){double angle=side*Math.PI/3;poly[side]=new PointF(left+(float)Math.Cos(angle)*25,top+(float)Math.Sin(angle)*25);}graph.DrawPolygon(pen,poly);float pulse=(float)(4+3*Math.Sin(time+row+col));graph.FillEllipse(brush,left,top,pulse,pulse);}
                    if(mode==12){float length=(float)(9+7*Math.Cos(time+col*.4+row));graph.DrawLine(pen,left-length,top,left+length,top);graph.DrawLine(pen,left,top-length,left,top+length);}
                    if(mode==18){float shift=(float)Math.Sin(time+col*.4+row*.35)*10;graph.FillEllipse(brush,left,top+shift,6+shift*.4f,6+shift*.4f);}
                }
            }else if(mode==4||mode==5||mode==6||mode==14){
                float cx=width*.55f,cy=height*.48f,span=Math.Max(width,height);
                if(mode==4){for(int ring=1;ring<=7;ring++){float rad=ring*span/12;graph.DrawEllipse(pen,cx-rad,cy-rad,2*rad,2*rad);}graph.DrawLine(pen,cx,cy,cx+span*(float)Math.Cos(time),cy+span*(float)Math.Sin(time));}
                if(mode==5)for(int ring=1;ring<=10;ring++){float rx=width*ring/19f,ry=height*ring/22f;graph.DrawEllipse(pen,cx-rx,cy-ry,rx*2,ry*2);graph.FillEllipse(brush,cx+rx*(float)Math.Cos(time+ring),cy+ry*(float)Math.Sin(time+ring),7,7);}
                if(mode==6){PointF prev=new PointF(cx,cy);for(int part=1;part<300;part++){double angle=part*.09+time;float rad=part*span/510;var next=new PointF(cx+rad*(float)Math.Cos(angle),cy+rad*(float)Math.Sin(angle));graph.DrawLine(pen,prev,next);prev=next;}}
                if(mode==14)for(int ring=0;ring<18;ring++){float rad=1+(ring*52+time*18)%(span+52);graph.DrawEllipse(pen,cx-rad,cy-rad,2*rad,2*rad);}
            }else if(mode==7||mode==8||mode==9||mode==10||mode==19){
                var random=new Random(91);PointF previous=PointF.Empty;
                for(int index=0;index<64;index++){float left=random.Next(width),top=random.Next(height),pace=random.Next(7,26);
                    if(mode==7){left+=(float)Math.Sin(time*.4+index)*14;top+=(float)Math.Cos(time*.4+index)*12;graph.FillEllipse(brush,left,top,4,4);if(index>0 && Math.Abs(left-previous.X)<width*.3)graph.DrawLine(pen,previous,new PointF(left,top));previous=new PointF(left,top);}
                    if(mode==8||mode==10){left=(left+time*pace*(mode==8?1:4))%width;top=(top+time*pace*(mode==8?4:1))%height;graph.DrawLine(pen,left,top,left+(mode==8?5:32),top+(mode==8?20:8));}
                    if(mode==9){top=height-(top+time*pace)%height;graph.DrawEllipse(pen,left+(float)Math.Sin(time+index)*8,top,pace,pace);}
                    if(mode==19){float rot=time*.3f+index;var tri=new PointF[3];for(int side=0;side<3;side++)tri[side]=new PointF(left+pace*(float)Math.Cos(rot+side*2.094),top+pace*(float)Math.Sin(rot+side*2.094));graph.DrawPolygon(pen,tri);}
                }
            }else if(mode==13){
                for(int ray=-10;ray<=10;ray++)graph.DrawLine(pen,width*.5f,height*.12f,width*(.5f+ray*.19f),height);
                for(int row=0;row<14;row++){float pos=((row+time*.65f)%14)/14;float top=height*(.12f+.88f*pos*pos);graph.DrawLine(pen,0,top,width,top);}
            }else if(mode==15){
                for(int left=0;left<width;left+=12){float amplitude=(float)Math.Abs(Math.Sin(left*.023+time)*Math.Cos(left*.005-time*.5))*height*.45f;graph.DrawLine(pen,left,height*.5f-amplitude,left,height*.5f+amplitude);}
            }else{
                int bands=mode==16?2:mode==17?24:12;
                for(int band=0;band<bands;band++){PointF prev=PointF.Empty;for(int left=0;left<width+14;left+=12){
                    float top=mode==16?height*(.5f+.31f*(float)Math.Sin(left*.018+time+band*Math.PI)):
                        height*((band+.5f)/bands)+(float)Math.Sin(left*.012+time+band*.24)*height*.09f;
                    if(mode==17)top+=(float)Math.Cos(left*.021-time*.5+band*.4)*height*.05f;
                    if(left>0)graph.DrawLine(pen,prev,new PointF(left,top));if(mode==16&&band==0&&left%36==0)graph.DrawLine(pen,left,top,left,height-top);prev=new PointF(left,top);
                }}
            }
        }
    }
}
static class FrameBlit {
    internal static void Paint(Graphics graphics,Bitmap frame,Rectangle target,Point source,Color canvas){
        var inside=Rectangle.Intersect(new Rectangle(source,target.Size),new Rectangle(Point.Empty,frame.Size));
        var state=graphics.Save();
        try{
            graphics.SetClip(target,CombineMode.Intersect);
            if(inside.Size!=target.Size)using(var fill=new SolidBrush(canvas))graphics.FillRectangle(fill,target);
            if(inside.Width>0 && inside.Height>0){
                var covered=new Rectangle(target.X+inside.X-source.X,target.Y+inside.Y-source.Y,inside.Width,inside.Height);
                graphics.SetClip(covered,CombineMode.Intersect);
                graphics.DrawImage(frame,covered,inside,GraphicsUnit.Pixel);
            }
        }finally{graphics.Restore(state);}
    }
}
class AnimationHost:TableLayoutPanel{
    public AnimationHost(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
    protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.ExStyle|=0x02000000;return cp;}}
    protected override void OnPaintBackground(PaintEventArgs e){
        var owner=FindForm() as Window;
        if(owner==null||!owner.Glass(this,e.Graphics,e.ClipRectangle,false))base.OnPaintBackground(e);
    }
}
class GlassTable:TableLayoutPanel{
    public GlassTable(){DoubleBuffered=true;}
    protected override void OnPaintBackground(PaintEventArgs e){
        var owner=FindForm() as Window;
        if(owner==null||!owner.PanelGlass(this,e.Graphics,e.ClipRectangle))base.OnPaintBackground(e);
    }
}
class GlassFlow:FlowLayoutPanel{
    public GlassFlow(){DoubleBuffered=true;}
    protected override void OnPaintBackground(PaintEventArgs e){
        var owner=FindForm() as Window;
        if(owner==null||!owner.PanelGlass(this,e.Graphics,e.ClipRectangle))base.OnPaintBackground(e);
    }
}
class ReadableCheckBox:CheckBox {
    internal Color DisabledInk {get;set;}
    public ReadableCheckBox(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
    protected override void OnPaint(PaintEventArgs e){
        if(Enabled){base.OnPaint(e);return;}
        int glyph=Math.Min(ClientSize.Height,13);
        var box=new Rectangle(0,(ClientSize.Height-glyph)/2,glyph,glyph);
        ControlPaint.DrawCheckBox(e.Graphics,box,ButtonState.Inactive|(Checked?ButtonState.Checked:ButtonState.Normal));
        int start=glyph+5;
        var bounds=new Rectangle(start,0,Math.Max(0,ClientSize.Width-start),ClientSize.Height);
        TextRenderer.DrawText(e.Graphics,Text,Font,bounds,DisabledInk,
            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
    }
}
class GlassProgress:Control{
    public GlassProgress(){DoubleBuffered=true;Height=16;AccessibleRole=AccessibleRole.ProgressBar;}
    protected override void OnPaint(PaintEventArgs e){
        var owner=FindForm() as Window;
        if(owner!=null)owner.PaintProgress(this,e.Graphics);
    }
}
class SurfaceGrid:DataGridView{
    public SurfaceGrid(){DoubleBuffered=true;}
    protected override void PaintBackground(Graphics graphics,Rectangle clip,Rectangle area){
        var owner=FindForm() as Window;
        if(owner!=null && owner.Glass(this,graphics,clip,false)){owner.Tint(graphics,clip,owner.GridEmptyFill);return;}
        base.PaintBackground(graphics,clip,area);
    }
    internal static void Outlining(Graphics g,string text,Font font,Rectangle rect,Color ink,TextFormatFlags flags,Rectangle clip){
        if(String.IsNullOrEmpty(text))return;
        var save=g.Save();
        try{
            g.SetClip(clip,CombineMode.Intersect);
            Color edge=Theme.Contrast(Color.Black,ink)>=Theme.Contrast(Color.White,ink)?Color.Black:Color.White;
            flags|=TextFormatFlags.PreserveGraphicsClipping;
            foreach(var side in new[]{new Point(-1,0),new Point(1,0),new Point(0,-1),new Point(0,1)}){
                var rim=rect;rim.Offset(side);TextRenderer.DrawText(g,text,font,rim,edge,flags);
            }
            TextRenderer.DrawText(g,text,font,rect,ink,flags);
        }finally{g.Restore(save);}
    }
}
class MotionButton:Button{
    readonly Timer clock=new Timer{Interval=20};float inset=2,target=2;
    public MotionButton(){FlatStyle=FlatStyle.Flat;DoubleBuffered=true;clock.Tick+=delegate{inset+=(target-inset)*.4f;if(Math.Abs(inset-target)<.12){inset=target;clock.Stop();}Invalidate();};}
    void Aim(float size){target=size;clock.Start();}
    protected override void OnMouseEnter(EventArgs args){base.OnMouseEnter(args);Aim(0);}
    protected override void OnMouseLeave(EventArgs args){base.OnMouseLeave(args);Aim(2);}
    protected override void OnMouseDown(MouseEventArgs args){base.OnMouseDown(args);Aim(4);}
    protected override void OnMouseUp(MouseEventArgs args){base.OnMouseUp(args);Aim(ClientRectangle.Contains(PointToClient(Cursor.Position))?0:2);}
    protected override void Dispose(bool disposing){if(disposing)clock.Dispose();base.Dispose(disposing);}
    protected override void OnPaint(PaintEventArgs args){
        var owner=FindForm() as Window;var rect=ClientRectangle;rect.Inflate(-(int)Math.Round(inset),-(int)Math.Round(inset));if(rect.Width<2||rect.Height<2)return;
        bool glass=owner!=null&&owner.Glass(this,args.Graphics,ClientRectangle,false);
        using(var fill=new SolidBrush(Color.FromArgb(glass?owner.Alpha:255,BackColor)))args.Graphics.FillRectangle(fill,rect);
        using(var pen=new Pen(FlatAppearance.BorderColor.IsEmpty?ForeColor:FlatAppearance.BorderColor))args.Graphics.DrawRectangle(pen,rect.X,rect.Y,rect.Width-1,rect.Height-1);
        Color ink=ForeColor;
        if(glass&&!String.IsNullOrEmpty(Text)){
            Size text=TextRenderer.MeasureText(Text,Font,new Size(rect.Width,rect.Height),TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
            int width=Math.Min(rect.Width,text.Width+7),height=Math.Min(rect.Height,text.Height+3);
            using(var backing=new SolidBrush(owner.ButtonTextBacking(BackColor)))
                args.Graphics.FillRectangle(backing,rect.X+(rect.Width-width)/2,rect.Y+(rect.Height-height)/2,width,height);
        }
        if(!Enabled){using(var inactive=new Pen(FlatAppearance.BorderColor.IsEmpty?ForeColor:FlatAppearance.BorderColor){DashStyle=DashStyle.Dot})
            args.Graphics.DrawRectangle(inactive,rect.X+2,rect.Y+2,Math.Max(0,rect.Width-5),Math.Max(0,rect.Height-5));}
        TextRenderer.DrawText(args.Graphics,Text,Font,rect,ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        if(Focused&&ShowFocusCues){rect.Inflate(-3,-3);ControlPaint.DrawFocusRectangle(args.Graphics,rect);}
    }
}
}
