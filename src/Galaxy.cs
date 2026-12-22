using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Azul {
internal static class Galaxy {
    const double Tau=Math.PI*2;
    struct PointLight {
        internal float Radius,Angle,X,Y,Size,Phase;
        internal int Tone,Level;
    }
    static readonly PointLight[] Field=MakeField();
    static readonly PointLight[] Arms=MakeArms();
    static readonly Color[] Night={
        Color.FromArgb(255,231,194),Color.FromArgb(116,190,255),Color.FromArgb(158,135,250),
        Color.FromArgb(238,130,201),Color.FromArgb(221,240,255),Color.FromArgb(249,161,121)
    };
    static readonly Color[] Day={
        Color.FromArgb(141,77,45),Color.FromArgb(35,96,174),Color.FromArgb(78,49,155),
        Color.FromArgb(157,57,126),Color.FromArgb(43,91,140),Color.FromArgb(169,71,89)
    };

    static PointLight[] MakeField(){
        var random=new Random(42);var result=new PointLight[156];
        for(int i=0;i<result.Length;i++)result[i]=new PointLight{
            X=(float)random.NextDouble(),Y=(float)random.NextDouble(),Tone=random.Next(1,5),
            Size=(float)(.52+Math.Pow(random.NextDouble(),3)*1.7),Phase=(float)(random.NextDouble()*Tau),
            Level=random.Next(1,5)
        };
        return result;
    }
    static PointLight[] MakeArms(){
        var random=new Random(276);var result=new PointLight[1040];
        for(int i=0;i<result.Length;i++){
            double radius=.025+.97*Math.Pow(random.NextDouble(),1.35);
            double scatter=(random.NextDouble()+random.NextDouble()+random.NextDouble()-1.5)*(.20+.64*radius);
            double angle=i%3*Tau/3+radius*5.3+scatter;
            if(i%12==0)angle=random.NextDouble()*Tau;
            int tone=radius<.18?0:radius<.42?2:i%8==0?5:i%4==0?3:1;
            if(i%11==0)tone=4;
            result[i]=new PointLight{Radius=(float)radius,Angle=(float)angle,Tone=tone,
                Size=(float)(.52+Math.Pow(random.NextDouble(),3)*2.15),Phase=(float)(random.NextDouble()*Tau),
                Level=random.Next(0,6)};
        }
        return result;
    }

    static void Light(Graphics g,float x,float y,float rx,float ry,Color hue,int strength){
        if(rx<1||ry<1)return;
        using(var path=new GraphicsPath()){
            path.AddEllipse(x-rx,y-ry,rx*2,ry*2);
            using(var glow=new PathGradientBrush(path)){
                glow.CenterColor=Color.FromArgb(strength,hue);
                glow.SurroundColors=new[]{Color.FromArgb(0,hue)};
                glow.FocusScales=new PointF(.08f,.10f);
                g.FillPath(glow,path);
            }
        }
    }

    internal static void Draw(Graphics g,int width,int height,Theme theme,double tick,bool header){
        if(width<2||height<2)return;
        bool dark=header||theme.Dark;
        var palette=dark?Night:Day;
        var state=g.Save();
        try{
            g.SetClip(new Rectangle(0,0,width,height),CombineMode.Intersect);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float cx=width*(header?.59f:.60f),cy=height*(header?.51f:.49f);
            float sx=Math.Min(width*.48f,height*(header?3.5f:.75f));
            float sy=Math.Min(height*(header?.72f:.42f),sx*.59f);
            double spin=tick*.115;
            double tilt=-.21;
            float tiltC=(float)Math.Cos(tilt),tiltS=(float)Math.Sin(tilt);
            var ink=new SolidBrush[6,8];
            try{
                int maxAlpha=dark?246:197;
                for(int hue=0;hue<6;hue++)for(int level=0;level<8;level++)
                    ink[hue,level]=new SolidBrush(Color.FromArgb(32+level*(maxAlpha-32)/7,palette[hue]));
                for(int i=0;i<Field.Length;i++){
                    var star=Field[i];
                    float x=(star.X*width+(float)(tick*(.35+(i%4)*.3)))%width,y=star.Y*height;
                    int shimmer=Math.Max(0,Math.Min(7,star.Level+(int)Math.Round(Math.Sin(tick*(1.3+i%4*.25)+star.Phase))));
                    g.FillEllipse(ink[star.Tone,shimmer],x,y,star.Size,star.Size);
                    if(i%39==0 && shimmer>2){
                        using(var ray=new Pen(Color.FromArgb(120,palette[star.Tone]))){
                            g.DrawLine(ray,x-3,y+1,x+5,y+1);g.DrawLine(ray,x+1,y-3,x+1,y+5);
                        }
                    }
                }
                Light(g,cx,cy,sx*.7f,sy*.85f,palette[2],dark?64:43);
                for(int arm=0;arm<3;arm++)for(int cloud=0;cloud<5;cloud++){
                    float r=.18f+cloud*.153f;
                    double angle=arm*Tau/3+r*5.3+spin;
                    float x=sx*r*(float)Math.Cos(angle),y=sy*r*(float)Math.Sin(angle);
                    Light(g,cx+x*tiltC-y*tiltS,cy+x*tiltS+y*tiltC,
                        sx*(.145f-.011f*cloud),sy*(.34f-.025f*cloud),palette[cloud%3+1],dark?36:27);
                }
                Light(g,cx,cy,sx*.23f,sy*.30f,palette[5],dark?105:48);
                Light(g,cx,cy,sx*.105f,sy*.15f,palette[0],dark?194:68);
                for(int i=0;i<Arms.Length;i++){
                    var star=Arms[i];
                    double angle=star.Angle+spin/(.92+star.Radius*.38);
                    float x=sx*star.Radius*(float)Math.Cos(angle),y=sy*star.Radius*(float)Math.Sin(angle);
                    float left=cx+x*tiltC-y*tiltS,top=cy+x*tiltS+y*tiltC;
                    int shimmer=Math.Max(0,Math.Min(7,star.Level+(int)Math.Round(Math.Sin(tick*(1.6+i%4*.3)+star.Phase))));
                    g.FillEllipse(ink[star.Tone,shimmer],left-star.Size/2,top-star.Size/2,star.Size,star.Size);
                }
                float heart=(float)(3.1+.65*Math.Sin(tick*1.25));
                g.FillEllipse(ink[0,7],cx-heart,cy-heart,heart*2,heart*2);
            }finally{
                foreach(var brush in ink)if(brush!=null)brush.Dispose();
            }
        }finally{g.Restore(state);}
    }
}
}
