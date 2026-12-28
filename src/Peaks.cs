using System;
using System.Runtime.InteropServices;

[ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface AudioMeter {
    void Maximum(out float value);
    void Channels(out int count);
    void Read(int count,[Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)] float[] samples);
}

struct Peaks {
    public float Left,Right;
    public void Include(float left,float right){
        if(left>Left)Left=Math.Min(1f,left);
        if(right>Right)Right=Math.Min(1f,right);
    }
    public double Width(double track,int volume,bool muted,bool right){
        return muted?0:track*(right?Right:Left)*(volume/100.0);
    }
}

sealed class PeakSource {
    public readonly string Key;
    readonly AudioMeter meter;
    readonly float[] values;
    PeakSource(string key,AudioMeter meter,int count){
        Key=key;this.meter=meter;values=new float[count];
    }
    public static PeakSource TryOpen(string key,object source){
        try{
            var meter=source as AudioMeter;
            if(meter==null)return null;
            meter.Channels(out int count);
            if(count>0&&count<=256)return new PeakSource(key,meter,count);
        }catch(COMException){}
        return null;
    }
    public bool Sample(ref Peaks peak){
        try{
            meter.Read(values.Length,values);
            peak.Include(values[0],values.Length==1?values[0]:values[1]);
            return true;
        }catch(COMException){return false;}
    }
}
