#if TEST
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;

static class TrayPreview {
    static void Text(Graphics g,string s,int x,int y,int size,Color color,bool strong=false,bool center=false,string family="Yu Gothic UI"){
        using(var font=new Font(family,size,strong?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))
        using(var format=new StringFormat{Alignment=center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center})
            g.DrawString(s,font,brush,x,y,format);
    }
    static void Draw(Graphics g,int i,int band,bool light,int status,int x,int y,int px){
        using(var bmp=TrayArt.Draw(i,band,light,status,px))g.DrawImageUnscaled(bmp,x-px/2,y-px/2);
    }
    public static void Make(){
        using(var bmp=new Bitmap(892,510))
        using(var g=Graphics.FromImage(bmp)){
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            var ink=Color.FromArgb(25,41,65);var sub=Color.FromArgb(79,99,122);
            g.Clear(Color.FromArgb(240,244,249));
            Text(g,Program.NameText,24,34,25,ink,true);
            Text(g,Lang.TrayIconsVolume,565,36,16,sub);
            for(int i=0;i<6;i++){
                int x=110+97*i;
                Text(g,((char)('A'+i)).ToString(),x,83,19,ink,true,true);
                Text(g,TrayArt.Titles[i],x,111,13,sub,false,true);
            }
            for(int k=0;k<2;k++){
                bool light=k==1;int y=134+131*k;
                var fg=light?ink:Color.White;
                using(var brush=new SolidBrush(light?Color.FromArgb(252,253,255):Color.FromArgb(25,28,33)))
                    g.FillRectangle(brush,20,y,852,123);
                for(int i=0;i<6;i++){
                    int x=110+97*i;
                    Draw(g,i,3,light,0,x,y+37,48);
                    Draw(g,i,3,light,0,x,y+96,20);
                }
                Text(g,"48 px",725,y+37,14,fg,false,true);
                Text(g,"20",43,y+96,12,fg,false,true);
                Text(g,"\uE70E",640,y+96,14,fg,false,true,"Segoe MDL2 Assets");
                Text(g,"A",671,y+96,17,fg,false,true);
                Text(g,"\uE839",709,y+96,18,fg,false,true,"Segoe MDL2 Assets");
                Text(g,"\uE995",739,y+96,18,fg,false,true,"Segoe MDL2 Assets");
                Text(g,"10:24",814,y+86,14,fg,false,true);
                Text(g,"2026/12/22",814,y+105,13,fg,false,true);
            }
            Text(g,Lang.StatusIndicators,27,439,16,ink,true);
            string[] labels={Lang.Mute,"0%","25%","50%","80%",Lang.ProtectionOff,Lang.Error};
            for(int i=0;i<7;i++){
                int x=224+97*i;
                Draw(g,2,Math.Min(3,i-1),true,Math.Max(0,i-4),x,434,30);
                Text(g,labels[i],x,472,14,sub,false,true);
            }
            bmp.Save("TrayComparison.png",ImageFormat.Png);
        }
    }
}
#endif
