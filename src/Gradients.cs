using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Azul {
class GradientPoint {
    public double X=.5,Y=.5;
    public int Radius=48,Opacity=90,Softness=72,Shape,Angle;
    public Color Color=Color.CornflowerBlue;
    public GradientPoint Copy(){return (GradientPoint)MemberwiseClone();}
    public void UpdateFrom(GradientPoint point){X=point.X;Y=point.Y;Radius=point.Radius;Opacity=point.Opacity;Softness=point.Softness;Shape=point.Shape;Angle=point.Angle;Color=point.Color;}
}
class GradientMesh : IDisposable {
    internal const int Limit=24;
    public readonly List<GradientPoint> Points=new List<GradientPoint>();
    Bitmap tile;
    int surfaceKey;
    double lastAspect, lastTick;
    string lastMotion;
    public bool Active {get{return Points.Any(p=>p.Opacity>0);}}
    static int Clamp(int value,int min,int max){return Math.Max(min,Math.Min(max,value));}
    public void Invalidate(){if(tile!=null){tile.Dispose();tile=null;}}
    public void Dispose(){Invalidate();}
    public void Replace(GradientMesh mesh){
        if(Object.ReferenceEquals(this,mesh))return;
        Points.Clear();Points.AddRange(mesh.Points.Select(p=>p.Copy()));Invalidate();
    }
    public GradientMesh Copy(){var mesh=new GradientMesh();mesh.Replace(this);return mesh;}
    public string Serialize(){
        return String.Join(";",Points.Take(Limit).Select(p=>String.Join(",",new[]{
            (int)Math.Round(p.X*10000),(int)Math.Round(p.Y*10000),p.Color.ToArgb(),p.Radius,p.Opacity,p.Softness,p.Shape,p.Angle
        }.Select(v=>v.ToString(CultureInfo.InvariantCulture)))));
    }
    public void Load(object encoded){
        Points.Clear();Invalidate();
        var text=encoded as string;
        if(String.IsNullOrEmpty(text)||text.Length>4096)return;
        foreach(string item in text.Split(';').Take(Limit)){
            var fields=item.Split(',');if(fields.Length!=6&&fields.Length!=8)continue;
            int[] v=new int[8];bool ok=true;
            for(int i=0;i<fields.Length;i++)ok&=Int32.TryParse(fields[i],NumberStyles.Integer,CultureInfo.InvariantCulture,out v[i]);
            if(!ok)continue;
            Points.Add(new GradientPoint{X=Clamp(v[0],0,10000)/10000.0,Y=Clamp(v[1],0,10000)/10000.0,Color=Color.FromArgb(v[2]|unchecked((int)0xff000000)),
                Radius=Clamp(v[3],5,150),Opacity=Clamp(v[4],0,100),Softness=Clamp(v[5],0,100),Shape=Clamp(v[6],0,3),Angle=Clamp(v[7],0,359)});
        }
    }
    public bool Draw(Graphics g,int width,int height,Theme theme,bool preview,double tick=0,GradientMotion motion=null){
        if(!Active||width<2||height<2)return false;
        double aspect=(double)width/height;
        Color background=theme.Canvas;
        int key=background.ToArgb()^(preview?0:theme.Dark?11:17);
        string motionKey=motion!=null&&motion.Active?motion.Save():null;
        if(tile==null||key!=surfaceKey||Math.Abs(lastAspect-aspect)>.015||lastMotion!=motionKey||(motionKey!=null&&lastTick!=tick)){
            Invalidate();surfaceKey=key;lastAspect=aspect;lastMotion=motionKey;lastTick=tick;
            tile=Generate(background,aspect,preview?0:theme.Dark?.65:.72,motionKey==null?Points: (IEnumerable<GradientPoint>)motion.Frame(Points,tick,aspect));
        }
        var state=g.Save();
        g.InterpolationMode=InterpolationMode.Bilinear;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        using(var edges=new ImageAttributes()){edges.SetWrapMode(WrapMode.TileFlipXY);g.DrawImage(tile,new Rectangle(0,0,width,height),0,0,tile.Width,tile.Height,GraphicsUnit.Pixel,edges);}
        g.Restore(state);
        return true;
    }
    Bitmap Generate(Color background,double aspect,double scrim,IEnumerable<GradientPoint> points){
        const int w=140,h=90;
        var result=new Bitmap(w,h,PixelFormat.Format32bppRgb);
        var data=result.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
        try{
            var pixels=new int[w*h];
            double fx=Math.Max(1,aspect),fy=Math.Max(1,1/aspect);
            var active=points.Where(p=>p.Opacity>0).ToArray();
            var radii=active.Select(p=>p.Radius/100.0).ToArray();
            var powers=active.Select(p=>3.1-1.85*p.Softness/100.0).ToArray();
            var cos=active.Select(p=>Math.Cos(p.Angle*Math.PI/180)).ToArray();
            var sin=active.Select(p=>Math.Sin(p.Angle*Math.PI/180)).ToArray();
            for(int yy=0;yy<h;yy++)for(int xx=0;xx<w;xx++){
                double x=xx/(double)(w-1),y=yy/(double)(h-1);
                double total=0,r=0,g=0,b=0,remaining=1;
                for(int i=0;i<active.Length;i++){
                    var p=active[i];double dx=(x-p.X)*fx/radii[i],dy=(y-p.Y)*fy/radii[i];
                    double d=dx*dx+dy*dy;
                    if(p.Shape!=0){
                        double rx=dx*cos[i]+dy*sin[i],ry=-dx*sin[i]+dy*cos[i];
                        double edge=p.Shape==1?Math.Max(Math.Abs(rx),Math.Abs(ry)):p.Shape==2?Math.Max(2*ry,1.732050807568877*Math.Abs(rx)-ry):SquareFrame.Field(rx,ry);
                        d=edge*edge;
                    }
                    if(d>10)continue;
                    double weight=(p.Shape==3?Math.Pow(Math.Max(0,1-Math.Sqrt(d)),1.8-1.4*p.Softness/100.0):Math.Exp(-2.3*Math.Pow(d,powers[i]/2)))*p.Opacity/100.0;
                    r+=weight*p.Color.R;g+=weight*p.Color.G;b+=weight*p.Color.B;total+=weight;
                    remaining*=1-weight;
                }
                var c=total<.00001?background:Effects.Mix(background,Color.FromArgb(Clamp((int)(r/total),0,255),Clamp((int)(g/total),0,255),Clamp((int)(b/total),0,255)),(1-remaining)*(1-scrim));
                pixels[yy*w+xx]=c.ToArgb();
            }
            for(int y=0;y<h;y++)Marshal.Copy(pixels,y*w,IntPtr.Add(data.Scan0,y*data.Stride),w);
        }finally{result.UnlockBits(data);}
        return result;
    }
}
class GradientCanvas : Control {
    internal readonly GradientMesh Mesh;
    readonly Theme theme;
    readonly ToolTip tips=new ToolTip();
    GradientPoint pressed,selectedPoint;
    bool rotating;
    double rotationOffset;
    Point start;
    bool moved;
    readonly Color[] defaults={Color.FromArgb(95,114,252),Color.FromArgb(241,75,160),Color.FromArgb(18,185,174),Color.FromArgb(248,149,73),Color.FromArgb(145,94,235)};
    internal GradientCanvas(Theme theme,GradientMesh draft){
        this.theme=theme;Mesh=draft;Dock=DockStyle.Fill;DoubleBuffered=true;ResizeRedraw=true;
        Cursor=Cursors.Cross;TabStop=true;
        AccessibleName="Lienzo de gradiente. Haz clic para añadir un punto; selecciona un punto para editarlo.";
        tips.SetToolTip(this,"Clic en el lienzo: añadir. Clic en un punto: opciones. Arrastra el centro para mover o el tirador para girar. Esc: descartar.");
    }
    protected override void Dispose(bool disposing){if(disposing)tips.Dispose();base.Dispose(disposing);}
    PointF LocationOf(GradientPoint p){return new PointF(Math.Max(9,Math.Min(Width-10,(float)(p.X*Math.Max(1,Width-1)))),Math.Max(9,Math.Min(Height-10,(float)(p.Y*Math.Max(1,Height-1)))));}
    void Changed(){Mesh.Invalidate();Invalidate();}
    GradientPoint Hit(Point pos){
        return Mesh.Points.LastOrDefault(p=>{var pt=LocationOf(p);var x=pt.X-pos.X;var y=pt.Y-pos.Y;return x*x+y*y<=225;});
    }
    void Place(GradientPoint p,Point pos){
        p.X=Math.Max(0,Math.Min(1,pos.X/(double)Math.Max(1,Width-1)));
        p.Y=Math.Max(0,Math.Min(1,pos.Y/(double)Math.Max(1,Height-1)));
    }
    PointF RotationHandle(GradientPoint p){
        var at=LocationOf(p);double a=(p.Angle-90)*Math.PI/180;
        float dx=38*(float)Math.Cos(a),dy=38*(float)Math.Sin(a);
        if(at.X+dx<8||at.Y+dy<8||at.X+dx>Width-9||at.Y+dy>Height-9){dx=-dx;dy=-dy;}
        return new PointF(Math.Max(8,Math.Min(Width-9,at.X+dx)),Math.Max(8,Math.Min(Height-9,at.Y+dy)));
    }
    static double AngleAt(PointF center,PointF point){return Math.Atan2(point.Y-center.Y,point.X-center.X)*180/Math.PI+90;}
    static double Distance(PointF a,PointF b){double dx=a.X-b.X,dy=a.Y-b.Y;return dx*dx+dy*dy;}
    void DrawGuide(Graphics g,GradientPoint p){
        var center=LocationOf(p);var end=RotationHandle(p);
        float radius=(float)(Math.Min(Math.Max(1,Width-1),Math.Max(1,Height-1))*p.Radius/100.0);
        using(var outline=new Pen(Color.FromArgb(176,255,255,255),1){DashStyle=DashStyle.Dash}){
            var state=g.Save();g.TranslateTransform(center.X,center.Y);g.RotateTransform(p.Angle);
            if(p.Shape==1)g.DrawRectangle(outline,-radius,-radius,2*radius,2*radius);
            else if(p.Shape==2)g.DrawPolygon(outline,new[]{new PointF(0,-radius),new PointF(.8660254f*radius,.5f*radius),new PointF(-.8660254f*radius,.5f*radius)});
            else if(p.Shape==3)SquareFrame.DrawOutline(g,outline,radius);
            else g.DrawEllipse(outline,-radius,-radius,2*radius,2*radius);
            g.Restore(state);
        }
        using(var line=new Pen(Color.FromArgb(40,44,60),4))g.DrawLine(line,center,end);
        using(var line=new Pen(Color.White,1.5f))g.DrawLine(line,center,end);
        g.FillEllipse(Brushes.White,end.X-5,end.Y-5,10,10);g.DrawEllipse(Pens.Black,end.X-5,end.Y-5,10,10);
        var tag=new Rectangle((int)Math.Max(3,Math.Min(Width-48,end.X+9)),(int)Math.Max(3,Math.Min(Height-22,end.Y-10)),43,20);
        using(var bg=new SolidBrush(theme.Legible(Color.FromArgb(26,31,47))))g.FillRectangle(bg,tag);
        TextRenderer.DrawText(g,p.Angle+"°",Font,tag,theme.Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        if(!Mesh.Draw(g,Width,Height,theme,true))g.Clear(theme.Canvas);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        if(selectedPoint!=null)DrawGuide(g,selectedPoint);
        using(var outer=new Pen(Color.FromArgb(25,29,43),3))
        using(var inner=new Pen(Color.White,1.55f)){
            foreach(var p in Mesh.Points){
                var at=LocationOf(p);var x=Math.Max(9,Math.Min(Width-10,at.X));var y=Math.Max(9,Math.Min(Height-10,at.Y));
                var circle=new RectangleF(x-7,y-7,14,14);
                using(var brush=new SolidBrush(p.Color))g.FillEllipse(brush,circle);
                g.DrawEllipse(outer,circle);g.DrawEllipse(inner,circle);
            }
        }
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
        Focus();start=e.Location;moved=false;
        rotating=selectedPoint!=null&&Distance(RotationHandle(selectedPoint),e.Location)<=100;
        pressed=rotating?selectedPoint:Hit(e.Location);
        if(rotating)rotationOffset=pressed.Angle-AngleAt(LocationOf(pressed),e.Location);
        else if(pressed!=null){selectedPoint=pressed;Invalidate();}
        Capture=true;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(pressed!=null&&Capture&&(e.Button&MouseButtons.Left)!=0){
            if(!moved && Math.Abs(start.X-e.X)+Math.Abs(start.Y-e.Y)<5)return;
            moved=true;
            if(rotating){int angle=(int)Math.Round(AngleAt(LocationOf(pressed),e.Location)+rotationOffset);pressed.Angle=(angle%360+360)%360;}
            else Place(pressed,e.Location);
            Changed();
        }
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);if(e.Button!=MouseButtons.Left || !Capture)return;
        Capture=false;var point=pressed;pressed=null;
        bool wasRotating=rotating;rotating=false;
        if(moved||wasRotating)return;
        if(point!=null){Edit(point);return;}
        if(Mesh.Points.Count>=GradientMesh.Limit){tips.Show("Hasta "+GradientMesh.Limit+" puntos.",this,e.X,e.Y,1600);return;}
        var added=new GradientPoint{Color=defaults[Mesh.Points.Count%defaults.Length]};
        Place(added,e.Location);Mesh.Points.Add(added);selectedPoint=added;Changed();
    }
    void Edit(GradientPoint point){
        var backup=point.Copy();
        using(var panel=new Form{Text="Opciones del punto",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(378,436),FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,Font=Font}){
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(14),ColumnCount=2,RowCount=10};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));
            var hex=new TextBox{Text="#"+(point.Color.ToArgb()&0xffffff).ToString("X6"),MaxLength=7,Anchor=AnchorStyles.Left,Width=105,AccessibleName="Color hexadecimal"};
            var swatch=new MotionButton{Text="Elegir color…",Dock=DockStyle.Fill};
            var colorRow=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};
            colorRow.Controls.Add(hex);swatch.Dock=DockStyle.None;swatch.AutoSize=true;colorRow.Controls.Add(swatch);
            var palette=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};
            NumericUpDown x=Number(0,100,(decimal)point.X*100,2),y=Number(0,100,(decimal)point.Y*100,2);
            NumericUpDown radius=Number(5,150,point.Radius,0),alpha=Number(0,100,point.Opacity,0),fade=Number(0,100,point.Softness,0);
            var shape=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=130,Anchor=AnchorStyles.Left,AccessibleName="Forma"};
            shape.Items.AddRange(new[]{"Círculo","Cuadrado","Triángulo","Marcos concéntricos"});shape.SelectedIndex=point.Shape;
            var angle=Number(0,359,point.Angle,0);angle.AccessibleName="Ángulo en grados";
            int row=0;
            Action<string,Control> add=delegate(string label,Control control){
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
                layout.Controls.Add(new Label{Text=label,AutoSize=true,Anchor=AnchorStyles.Left},0,row);
                layout.Controls.Add(control,1,row++);
            };
            add("Color HEX / RGB",colorRow);add("Muestras",palette);add("Posición X (%)",x);add("Posición Y (%)",y);
            add("Alcance (%)",radius);add("Opacidad (%)",alpha);add("Suavidad (%)",fade);add("Forma",shape);add("Ángulo (°)",angle);
            var buttons=new FlowLayoutPanel{FlowDirection=FlowDirection.RightToLeft,Dock=DockStyle.Fill,WrapContents=false};
            var apply=new MotionButton{Text="Aplicar",AutoSize=true,DialogResult=DialogResult.OK};
            var cancel=new MotionButton{Text="Cancelar",AutoSize=true,DialogResult=DialogResult.Cancel};
            var delete=new MotionButton{Text="Borrar punto",AutoSize=true,DialogResult=DialogResult.Abort};
            var duplicate=new MotionButton{Text="Duplicar",AutoSize=true,DialogResult=DialogResult.Retry,Enabled=Mesh.Points.Count<GradientMesh.Limit};
            buttons.Controls.Add(apply);buttons.Controls.Add(cancel);buttons.Controls.Add(delete);buttons.Controls.Add(duplicate);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,45));layout.Controls.Add(buttons,0,row);layout.SetColumnSpan(buttons,2);
            panel.Controls.Add(layout);panel.AcceptButton=apply;panel.CancelButton=cancel;
            theme.Apply(panel);
            delete.FlatAppearance.BorderColor=Color.FromArgb(210,71,86);
            hex.AccessibleDescription="Escribe seis dígitos; Elegir color permite editar sus canales RGB.";
            radius.AccessibleDescription="Radio relativo al lado menor del lienzo.";
            Action update=delegate{
                point.X=(double)x.Value/100;point.Y=(double)y.Value/100;point.Radius=(int)radius.Value;point.Opacity=(int)alpha.Value;point.Softness=(int)fade.Value;point.Shape=shape.SelectedIndex;point.Angle=(int)angle.Value;
                int rgb;var clean=hex.Text.Trim().TrimStart('#');bool valid=clean.Length==6&&Int32.TryParse(clean,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out rgb);
                if(valid){rgb=Int32.Parse(clean,NumberStyles.HexNumber,CultureInfo.InvariantCulture);point.Color=Color.FromArgb(rgb|unchecked((int)0xff000000));}
                apply.Enabled=valid;duplicate.Enabled=valid&&Mesh.Points.Count<GradientMesh.Limit;
                swatch.BackColor=theme.Legible(point.Color);swatch.FlatAppearance.BorderColor=point.Color;swatch.ForeColor=theme.Ink;
                Changed();
            };
            EventHandler numeric=delegate{update();};
            foreach(var input in new[]{x,y,radius,alpha,fade,angle})input.ValueChanged+=numeric;
            shape.SelectedIndexChanged+=numeric;
            hex.TextChanged+=numeric;
            foreach(Color c in defaults.Concat(new[]{Color.White,Color.Black})){
                var chip=new Button{Width=18,Height=22,Margin=new Padding(2),FlatStyle=FlatStyle.Flat,BackColor=c,AccessibleName="#"+(c.ToArgb()&0xffffff).ToString("X6")};
                Color selected=c;chip.Click+=delegate{hex.Text="#"+(selected.ToArgb()&0xffffff).ToString("X6");};palette.Controls.Add(chip);
            }
            swatch.Click+=delegate{using(var picker=new ColorDialog{Color=point.Color,FullOpen=true,AnyColor=true})
                if(picker.ShowDialog(panel)==DialogResult.OK)hex.Text="#"+(picker.Color.ToArgb()&0xffffff).ToString("X6");};
            update();
            var result=panel.ShowDialog(FindForm());
            if(result==DialogResult.Abort){Mesh.Points.Remove(point);selectedPoint=null;}
            else if(result==DialogResult.Retry){var copy=point.Copy();copy.X=copy.X>.94?copy.X-.06:copy.X+.06;Mesh.Points.Add(copy);}
            else if(result!=DialogResult.OK)point.UpdateFrom(backup);
            Changed();
        }
    }
    static NumericUpDown Number(int min,int max,decimal value,int decimals){
        return new NumericUpDown{Minimum=min,Maximum=max,Value=Math.Max(min,Math.Min(max,value)),DecimalPlaces=decimals,Width=104,Anchor=AnchorStyles.Left};
    }
}
static class GradientEditor {
    internal static bool Edit(Form owner,Theme theme,Size mainCanvas){
        var work=Screen.FromControl(owner).WorkingArea;
        using(var draft=theme.Gradient.Copy())
        using(var editor=new Form{Text="Configurar gradiente · cierra para volver a Apariencia",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(Math.Max(430,Math.Min(work.Width-60,mainCanvas.Width-36)),Math.Max(280,Math.Min(work.Height-90,mainCanvas.Height-36))),
            MinimumSize=new Size(420,300),KeyPreview=true,Font=owner.Font}){
            bool discard=false;
            var surface=new GradientCanvas(theme,draft);
            editor.Controls.Add(surface);
            editor.KeyDown+=delegate(object sender,KeyEventArgs args){if(args.KeyCode==Keys.Escape){discard=true;args.SuppressKeyPress=true;editor.Close();}};
            editor.ShowDialog(owner);
            if(discard)return false;
            theme.Gradient.Replace(draft);return true;
        }
    }
}
}