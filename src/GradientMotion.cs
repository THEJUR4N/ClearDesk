using System;
using System.Drawing;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Azul {
class GradientMotion {
    internal static readonly string[] Modes={"Sin movimiento","Giro en conjunto","Órbita individual","Intercambiar posiciones","Recorrido aleatorio","Oleaje","Pulso","Giro sobre su eje"};
    internal int Mode,Speed=50,Strength=65,Direction,Seed=14273,Transition=1,MinSpeed=20,MaxSpeed=80,ChangeEvery=8;
    internal bool RandomSpeed;
    double accumulated;
    int accumulatedSteps;
    string settingsKey;
    internal bool SpinShapes=true;
    internal bool Active {get{return Mode>0&&Strength>0;}}
    static int Bound(int v,int min,int max){return Math.Max(min,Math.Min(max,v));}
    internal string Save(){return String.Join(",",new[]{Mode,Speed,Strength,Direction,Seed,Transition,SpinShapes?1:0,RandomSpeed?1:0,MinSpeed,MaxSpeed,ChangeEvery}.Select(v=>v.ToString(CultureInfo.InvariantCulture)));}
    internal void Load(object data){
        Mode=0;Speed=50;Strength=65;Direction=0;Seed=14273;Transition=1;SpinShapes=true;RandomSpeed=false;MinSpeed=20;MaxSpeed=80;ChangeEvery=8;
        settingsKey=null;
        var s=data as string;if(String.IsNullOrEmpty(s)||s.Length>160)return;
        var items=s.Split(',');if(items.Length!=7&&items.Length!=11)return;
        var v=new int[items.Length];
        for(int i=0;i<v.Length;i++)if(!Int32.TryParse(items[i],NumberStyles.Integer,CultureInfo.InvariantCulture,out v[i]))return;
        Mode=Bound(v[0],0,Modes.Length-1);Speed=Bound(v[1],1,100);Strength=Bound(v[2],0,100);Direction=Bound(v[3],0,2);
        Seed=v[4];Transition=Bound(v[5],0,1);SpinShapes=v[6]!=0;
        if(v.Length>7){RandomSpeed=v[7]!=0;MinSpeed=Bound(v[8],1,100);MaxSpeed=Bound(v[9],MinSpeed,100);ChangeEvery=Bound(v[10],2,120);}
    }
    static double Blend(double a,double b,double t){return a+(b-a)*t;}
    static double Inside(double v){return Math.Max(0,Math.Min(1,v));}
    static int Wrap(int value,int size){return ((value%size)+size)%size;}
    static int WrapAngle(int value){return Wrap(value,360);}
    double RandomCoordinate(int step,int index,int axis){
        unchecked{
            uint n=(uint)Seed ^ (uint)(step*1597334677) ^ (uint)(index*3812015801L) ^ (uint)(axis*1013904223);
            n^=n>>16;n*=0x7feb352d;n^=n>>15;n*=0x846ca68b;n^=n>>16;
            return .08+.84*(n/(double)UInt32.MaxValue);
        }
    }
    double Rate(int section){
        double speed=RandomSpeed?Blend(MinSpeed,MaxSpeed,(RandomCoordinate(section,91,1)-.08)/.84):Speed;
        int sign=Direction==1?-1:Direction==2?(RandomCoordinate(section,111,2)<.5?-1:1):1;
        return (.045+.34*Math.Pow(speed/100.0,1.35))*sign;
    }
    double SegmentTravel(int section,double seconds){
        double current=Rate(section),previous=section==0?current:Rate(section-1);
        double fade=Math.Min(1,ChangeEvery*.25);
        double t=Math.Min(seconds,fade);
        return previous*t+(current-previous)*t*t/(2*fade)+Math.Max(0,seconds-fade)*current;
    }
    internal double Phase(double elapsed){
        if(Direction!=2&&!RandomSpeed)return elapsed*Rate(0);
        string key=Save();int section=(int)Math.Floor(elapsed/ChangeEvery);
        if(settingsKey!=key||section<accumulatedSteps){settingsKey=key;accumulated=0;accumulatedSteps=0;}
        while(accumulatedSteps<section){accumulated+=SegmentTravel(accumulatedSteps,ChangeEvery);accumulatedSteps++;}
        return accumulated+SegmentTravel(section,elapsed-section*ChangeEvery);
    }
    internal GradientPoint[] Frame(IList<GradientPoint> points,double seconds,double aspect){
        if(!Active||seconds<=0||points.Count==0)return points.ToArray();
        int n=points.Count;
        double force=Strength/100.0;
        double phase=Phase(seconds);
        double theta=phase*2*Math.PI;
        int step=(int)(Math.Floor(phase)%1000000000.0);
        double f=phase-Math.Floor(phase);
        if(Transition==1)f=f*f*(3-2*f);
        double ax=Math.Max(1,aspect),ay=Math.Max(1,1/aspect);
        double cos=Math.Cos(theta),sin=Math.Sin(theta);
        var painted=new GradientPoint[n];
        for(int i=0;i<n;i++){
            var source=points[i];var point=source.Copy();double x=source.X,y=source.Y,turn=0;
            double stagger=i*(Math.PI*2/Math.Max(2,n));
            if(Mode==1){
                double px=(x-.5)*ax,py=(y-.5)*ay;
                x=.5+(px*cos-py*sin)/ax;y=.5+(px*sin+py*cos)/ay;turn=theta*180/Math.PI;
            }else if(Mode==2){
                x+=.25*(Math.Cos(theta+stagger)-Math.Cos(stagger))/ax;
                y+=.25*(Math.Sin(theta+stagger)-Math.Sin(stagger))/ay;
                turn=theta*180/Math.PI;
            }else if(Mode==3&&n>1){
                var a=points[Wrap(i+step,n)];var b=points[Wrap(i+step+1,n)];
                x=Blend(a.X,b.X,f);y=Blend(a.Y,b.Y,f);turn=45*Math.Sin(theta);
            }else if(Mode==4){
                int next=step+1;
                x=Blend(step==0?x:RandomCoordinate(step,i,1),next==0?source.X:RandomCoordinate(next,i,1),f);
                y=Blend(step==0?y:RandomCoordinate(step,i,2),next==0?source.Y:RandomCoordinate(next,i,2),f);
                turn=65*(Math.Sin(theta+stagger)-Math.Sin(stagger));
            }else if(Mode==5){
                x+=.16*(Math.Sin(theta+stagger)-Math.Sin(stagger));
                y+=.10*(Math.Sin(theta*.7+stagger)-Math.Sin(stagger));turn=30*Math.Sin(theta+stagger)-30*Math.Sin(stagger);
            }else if(Mode==6){
                double pulse=Math.Sin(theta+stagger)-Math.Sin(stagger);
                point.Radius=Bound((int)Math.Round(source.Radius*(1+.3*force*pulse)),5,150);
                turn=40*pulse;
            }
            if(Mode==7)turn=theta*180/Math.PI;
            point.X=Inside(Blend(source.X,x,force));point.Y=Inside(Blend(source.Y,y,force));
            if(SpinShapes||Mode==7)point.Angle=WrapAngle(source.Angle+(int)Math.Round((turn*force)%360));
            painted[i]=point;
        }
        return painted;
    }
}
class GradientMotionPreview:Control{
    readonly Theme theme;
    readonly GradientMotion motion;
    readonly GradientMesh sample;
    internal double Seconds;
    public GradientMotionPreview(Theme theme,GradientMotion motion){
        this.theme=theme;this.motion=motion;sample=theme.Gradient.Copy();
        DoubleBuffered=true;ResizeRedraw=true;Dock=DockStyle.Fill;
        AccessibleName="Vista previa del gradiente en movimiento";
    }
    protected override void Dispose(bool disposing){if(disposing)sample.Dispose();base.Dispose(disposing);}
    protected override void OnPaint(PaintEventArgs e){
        if(!sample.Draw(e.Graphics,Width,Height,theme,true,Seconds,motion))
            TextRenderer.DrawText(e.Graphics,"Añade puntos en Configurar gradiente para ver el movimiento.",Font,ClientRectangle,theme.Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak);
    }
}
static class GradientMotionEditor{
    internal static bool Edit(Form owner,Theme theme){
        var draft=new GradientMotion();draft.Load(theme.GradientAnimation.Save());
        using(var dialog=new Form{Text="Animación del gradiente",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(535,580),MinimumSize=new Size(505,595),Font=owner.Font})
        using(var timer=new Timer{Interval=90}){
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(14),ColumnCount=2};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55));
            int row=0;Action<string,Control> add=delegate(string label,Control field){
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute,31));
                layout.Controls.Add(new Label{Text=label,AutoSize=true,Anchor=AnchorStyles.Left},0,row);
                layout.Controls.Add(field,1,row++);
            };
            var mode=Options(GradientMotion.Modes,draft.Mode);var direction=Options(new[]{"Derecha / hacia delante","Izquierda / inverso","Aleatorio por intervalo"},draft.Direction);
            var transition=Options(new[]{"Lineal","Suave (acelera y frena)"},draft.Transition);
            var speed=Number(1,100,draft.Speed);var strength=Number(0,100,draft.Strength);
            var speedMode=Options(new[]{"Velocidad fija","Velocidad aleatoria"},draft.RandomSpeed?1:0);
            var min=Number(1,100,draft.MinSpeed);var max=Number(1,100,draft.MaxSpeed);var interval=Number(2,120,draft.ChangeEvery);
            var speedRange=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};
            speedRange.Controls.Add(min);speedRange.Controls.Add(max);min.AccessibleName="Velocidad mínima";max.AccessibleName="Velocidad máxima";
            var spin=new ReadableCheckBox{Text="Girar las formas",AutoSize=true,Checked=draft.SpinShapes};
            var seed=Number(Int32.MinValue,Int32.MaxValue,draft.Seed);
            var newSeed=new MotionButton{Text="Otra secuencia",AutoSize=true};
            var seedRow=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};
            seedRow.Controls.Add(seed);seedRow.Controls.Add(newSeed);
            add("Movimiento",mode);add("Sentido",direction);add("Tipo de velocidad",speedMode);add("Velocidad fija (%)",speed);
            add("Velocidad mín. / máx. (%)",speedRange);add("Cambiar cada (segundos)",interval);add("Intensidad (%)",strength);
            add("Transición de posiciones",transition);add("Formas",spin);add("Secuencia aleatoria",seedRow);
            var preview=new GradientMotionPreview(theme,draft){Margin=new Padding(1,10,1,8)};
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.Controls.Add(preview,0,row++);layout.SetColumnSpan(preview,2);
            var actions=new FlowLayoutPanel{FlowDirection=FlowDirection.RightToLeft,Dock=DockStyle.Fill,WrapContents=false};
            var apply=new MotionButton{Text="Aplicar",AutoSize=true,DialogResult=DialogResult.OK};
            var cancel=new MotionButton{Text="Cancelar",AutoSize=true,DialogResult=DialogResult.Cancel};
            var play=new MotionButton{Text="Pausar vista previa",AutoSize=true};
            var reset=new MotionButton{Text="Predeterminado",AutoSize=true};
            actions.Controls.Add(apply);actions.Controls.Add(cancel);actions.Controls.Add(play);actions.Controls.Add(reset);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,39));layout.Controls.Add(actions,0,row);layout.SetColumnSpan(actions,2);
            dialog.Controls.Add(layout);dialog.AcceptButton=apply;dialog.CancelButton=cancel;theme.Apply(dialog);
            EventHandler change=delegate{
                draft.Mode=mode.SelectedIndex;draft.Speed=(int)speed.Value;draft.Strength=(int)strength.Value;draft.Direction=direction.SelectedIndex;
                draft.Transition=transition.SelectedIndex;draft.SpinShapes=spin.Checked;draft.Seed=(int)seed.Value;
                draft.RandomSpeed=speedMode.SelectedIndex==1;draft.MinSpeed=(int)Math.Min(min.Value,max.Value);draft.MaxSpeed=(int)Math.Max(min.Value,max.Value);draft.ChangeEvery=(int)interval.Value;
                speed.Enabled=!draft.RandomSpeed;speedRange.Enabled=draft.RandomSpeed;spin.Enabled=draft.Mode!=7;interval.Enabled=draft.RandomSpeed||draft.Direction==2;
                seedRow.Enabled=draft.Mode==4||draft.RandomSpeed||draft.Direction==2; transition.Enabled=draft.Mode==3||draft.Mode==4;
                preview.Seconds=0;preview.Invalidate();
            };
            foreach(var x in new[]{mode,direction,transition,speedMode})x.SelectedIndexChanged+=change;
            foreach(var x in new[]{seed,speed,strength,min,max,interval})x.ValueChanged+=change;
            spin.CheckedChanged+=change;
            newSeed.Click+=delegate{seed.Value=BitConverter.ToInt32(Guid.NewGuid().ToByteArray(),0);};
            reset.Click+=delegate{mode.SelectedIndex=0;speed.Value=50;strength.Value=65;direction.SelectedIndex=0;transition.SelectedIndex=1;spin.Checked=true;seed.Value=14273;speedMode.SelectedIndex=0;min.Value=20;max.Value=80;interval.Value=8;};
            play.Click+=delegate{timer.Enabled=!timer.Enabled;play.Text=timer.Enabled?"Pausar vista previa":"Reanudar vista previa";};
            timer.Tick+=delegate{if(draft.Active){preview.Seconds+=.09;preview.Invalidate();}};
            change(null,EventArgs.Empty);timer.Start();
            if(dialog.ShowDialog(owner)!=DialogResult.OK)return false;
            theme.GradientAnimation.Load(draft.Save());
            return true;
        }
    }
    static ComboBox Options(string[] options,int selected){
        var c=new ComboBox{Anchor=AnchorStyles.Left|AnchorStyles.Right,DropDownStyle=ComboBoxStyle.DropDownList};
        c.Items.AddRange(options);c.SelectedIndex=selected;return c;
    }
    static NumericUpDown Number(int min,int max,int value){
        return new NumericUpDown{Minimum=min,Maximum=max,Value=value,Width=105,Anchor=AnchorStyles.Left};
    }
}
}