using System;
using System.Drawing;
using System.Drawing.Drawing2D;

static class TrayArt {
    public static string[] Titles=>new[]{Lang.Mono,Lang.BlueSpeaker,Lang.BlueWaves,Lang.Shield,Lang.Equalizer,Lang.Star};
    public static int Band(int level,bool mute)=>mute?-1:level<=0?0:level<=33?1:level<=66?2:3;
    public static Bitmap Draw(int style,int band,bool light,int status,int pixels){
        var bmp=new Bitmap(pixels,pixels);
        Color ink=light?Color.FromArgb(26,33,42):Color.White;
        Color blue=light?Color.FromArgb(0,106,184):Color.FromArgb(74,207,255);
        using(var g=Graphics.FromImage(bmp))
        using(var body=new SolidBrush(style==1?blue:ink))
        using(var wave=new Pen(style==2?blue:ink,2.65f))
        using(var accent=new SolidBrush(blue))
        using(var shadow=new SolidBrush(light?Color.White:Color.FromArgb(22,25,29))){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(pixels/32f,pixels/32f);
            wave.StartCap=wave.EndCap=LineCap.Round;
            if(style==4&&band>=0){
                int[] lengths={10,20,28,16,8};
                for(int i=0;i<5;i++){
                    float h=band==0?3:lengths[i]*(band+1)/4f;
                    g.FillRectangle(i==2?accent:body,2+i*6,16-h/2,4,h);
                }
            }else{
                g.FillPolygon(body,new[]{new Point(1,11),new Point(7,11),new Point(14,5),new Point(14,27),new Point(7,21),new Point(1,21)});
                if(band<0){
                    g.DrawLine(wave,20,11,29,21);g.DrawLine(wave,20,21,29,11);
                }else if(style==3){
                    g.FillPolygon(accent,new[]{new Point(17,10),new Point(24,7),new Point(31,10),new Point(30,20),new Point(24,26),new Point(18,20)});
                    using(var p=new Pen(shadow,2))g.DrawLines(p,new[]{new Point(20,16),new Point(23,19),new Point(28,13)});
                }else if(style==5){
                    var star=new PointF[10];
                    for(int k=0;k<10;k++){
                        double a=k*Math.PI/5-Math.PI/2,r=k%2==0?8.6:4.15;
                        star[k]=new PointF(23.5f+(float)(r*Math.Cos(a)),16+(float)(r*Math.Sin(a)));
                    }
                    using(var gold=new SolidBrush(light?Color.DarkGoldenrod:Color.FromArgb(255,208,80)))g.FillPolygon(gold,star);
                }else{
                    for(int i=0;i<band;i++){
                        float radius=6+i*5;
                        g.DrawArc(wave,13-radius,16-radius,radius*2,radius*2,-43,86);
                    }
                }
            }
            if(status!=0){
                g.FillEllipse(shadow,19,19,13,13);
                g.FillEllipse(status==1?Brushes.Orange:Brushes.Red,21,21,9,9);
            }
        }
        return bmp;
    }
}
