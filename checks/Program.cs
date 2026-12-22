using Revo;
using System.Diagnostics;
using System.Runtime.InteropServices;
using static System.Math;
const int Fs=48000, Block=960;
static void Require(bool result,string name){if(!result)throw new Exception(name);}
static double Db(double power)=>10*Log10(Max(1e-18,power));
static double Energy(float[] data)=>data.Average(x=>(double)x*x);
float[] speech;
if(args.Length>0)speech=MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(args[0])).ToArray();
else{
    speech=new float[6*Fs];
    for(int i=0;i<speech.Length;i++){
        double t=(double)i/Fs, phase=2*PI*(170*t+7*Sin(4*t));
        speech[i]=(float)(Max(0,Sin(11*t))*(.2*Sin(phase)+.1*Sin(phase*3)+.04*Cos(phase*7)));
    }
}
var random=new Random(765);
var white=new float[((speech.Length+Block-1)/Block)*Block+4*Fs];
for(int i=0;i<white.Length;i++)white[i]=(float)((random.NextDouble()-.5)*Sqrt(12));
var clean=new float[white.Length];
speech.CopyTo(clean,2*Fs);
double reference=Energy(speech);
var device=new object();
var stereo=new float[Block*2];
var filter=new NoiseSuppressor();
foreach(int snr in new[]{18,10,5,0}){
    float amp=(float)Sqrt(reference/Pow(10,snr/10.0));
    var noisy=white.Select((v,i)=>v*amp+clean[i]).ToArray();
    var denoised=new float[noisy.Length];
    var instance=new NoiseSuppressor();
    for(int i=0;i<noisy.Length;i+=Block){
        for(int j=0;j<Block;j++)stereo[2*j]=stereo[2*j+1]=noisy[i+j];
        instance.Apply(stereo,device,true);
        for(int j=0;j<Block;j++){
            Require(float.IsFinite(stereo[2*j])&&Abs(stereo[2*j]-stereo[2*j+1])<.0001,"channels");
            denoised[i+j]=stereo[2*j];
        }
    }
    const int delay=480;
    double noiseReduction=Db(Energy(noisy[Fs..(Fs*2)])/Energy(denoised[Fs..(Fs*2)]));
    double error=0,dot=0,power=0,cleanPower=0;
    for(int i=0;i<speech.Length;i++){
        double y=denoised[i+Fs*2+delay], x=speech[i];
        error+=Pow(y-x,2);dot+=x*y;power+=y*y;cleanPower+=x*x;
    }
    double after=Db(cleanPower/error), voiceDb=Db(Pow(dot/cleanPower,2));
    Console.WriteLine($"Input {snr} dB, output SNR {after:F2} dB, white attenuation in pauses {noiseReduction:F2} dB, speech level change {voiceDb:F2} dB, correlation {dot/Sqrt(power*cleanPower):F3}");
    Require(noiseReduction>18&&voiceDb>-4&&after>snr+1,"denoising");
}
var click=new NoiseSuppressor();
Array.Clear(stereo);
stereo[347]=.9f;
click.Apply(stereo,device,true);
Require(stereo.Max(x=>Abs(x))<.01,"isolated click");
var test=new object();
for(int i=0;i<Block;i++){stereo[2*i]=(float)Sin(i*2*PI/48)*.3f;stereo[2*i+1]=0;}
var original=stereo.ToArray();
filter.Apply(stereo,test,false);
Require(original.SequenceEqual(stereo),"bypass must be bit-exact");
filter.Apply(stereo,test,true);
Require(stereo.Where((x,i)=>i%2==1).All(x=>Abs(x)<.00001),"stereo isolation");
Array.Clear(stereo);
filter.Apply(stereo,null,true);
filter.Apply(stereo,test,true);
Require(stereo.All(x=>x==0),"stale samples after mute");
original.CopyTo(stereo,0);filter.Apply(stereo,test,true);Array.Clear(stereo);filter.Apply(stereo,device,true);
Require(stereo.All(x=>x==0),"stale samples after device change");
for(int i=0;i<2000;i++){original.CopyTo(stereo,0);filter.Apply(stereo,device,true);}
Thread.Sleep(120);
const int Runs=6000;
var timer=new Stopwatch();
var allocated=GC.GetAllocatedBytesForCurrentThread();
timer.Start();
for(int i=0;i<Runs;i++){original.CopyTo(stereo,0);filter.Apply(stereo,device,true);}
timer.Stop();
allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;
Console.WriteLine($"{Runs} x 20 ms frames, {timer.Elapsed.TotalMilliseconds/Runs:F4} ms/frame, {allocated} heap bytes in loop");
Require(allocated==0&&timer.Elapsed.TotalMilliseconds/Runs<10,"performance");
Console.WriteLine("PASS");