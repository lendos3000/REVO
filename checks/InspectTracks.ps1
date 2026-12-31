[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$FFmpeg,
    [Parameter(Mandatory=$true)][string]$TestFolder
)
$ErrorActionPreference='Stop'
# Inspect only synthetic recordings from --check-reconnect, --check-encoders and --check-outputs.
# These fixtures contain 440/660 Hz system signals and an 880 Hz microphone.
Add-Type -TypeDefinition @"
using System;
using System.IO;
using System.Diagnostics;
public static class TrackProbe {
 public static string Inspect(string ffmpeg,string file,int index,int second=0,int mask=-1){
  var info=new ProcessStartInfo(ffmpeg,"-loglevel error -nostdin -i \""+file+"\" -map 0:a:"+index+" -ac 1 -ar 48000 -f f32le pipe:1"){
   UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true
  };
  using(var proc=Process.Start(info))
  using(var memory=new MemoryStream()){
   proc.StandardOutput.BaseStream.CopyTo(memory);
   proc.WaitForExit();
   if(proc.ExitCode!=0)throw new Exception("decode failed");
   float[] samples=new float[memory.Length/4];
   Buffer.BlockCopy(memory.GetBuffer(),0,samples,0,(int)memory.Length);
   int n=samples.Length/4800;
   if(mask>=0){
     if(n<second*10+10)throw new Exception("Short recording");
     Array.Copy(samples,second*48000,samples,0,48000);
     n=10;
   }
   string result="windows="+n;
   if(n<15&&mask<0)throw new Exception("not enough samples");
   foreach(int hz in new int[]{440,660,880}){
     double w=2*Math.PI*hz/48000,cos=2*Math.Cos(w);
     double peak=0;int active=0;
     for(int j=0;j<n;j++){
       double x=0,y=0;
       for(int i=0;i<4800;i++){double tmp=cos*x-y+samples[j*4800+i];y=x;x=tmp;}
       double amplitude=2*Math.Sqrt(x*x+y*y-cos*x*y)/4800;
       if(amplitude>.01)active++;
       peak=Math.Max(peak,amplitude);
     }
     bool expected=index==0||index==1&&hz!=880||index==2&&hz==880;
     if(mask>=0)expected=(mask&(hz==440?1:hz==660?2:4))!=0;
     result+=" "+hz+"Hz="+active+"/"+n+"("+peak.ToString("F4")+")";
     if(expected?active<n*.9:active>0)throw new Exception("Unexpected spectrum: "+result);
   }
   return result;
  }
 }
}
"@
foreach($name in 'manual.mp4','replay.mp4','rolling.mp4','offline.mp4'){
 $f=Get-Item -LiteralPath (Join-Path $TestFolder $name)
 foreach($i in 0..2){"$($f.Name) $(@('Mix','System','Mic')[$i]) "+[TrackProbe]::Inspect($FFmpeg,$f.FullName,$i)}
}
foreach($name in 'encoders.mp4','adaptive-record.mp4','adaptive-replay.mp4'){
 $path=Join-Path $TestFolder $name
 if(!(Test-Path -LiteralPath $path)){continue}
 foreach($i in 0..2){"$name $(@('Mix','System','Mic')[$i]) "+[TrackProbe]::Inspect($FFmpeg,$path,$i)}
}
$single=Get-Item -LiteralPath (Join-Path $TestFolder 'single.mp4')
"Single Mix "+[TrackProbe]::Inspect($FFmpeg,$single.FullName,0)
foreach($name in 'outputs-replay.mp4','outputs-record.mp4'){
 $path=Join-Path $TestFolder $name
 if(!(Test-Path -LiteralPath $path)){continue}
 $masks=@(5,6,4,7,4,1,5)
 for($i=0;$i -lt $masks.Length;$i++){
    $start=1+3*$i
    "$name $start s "+[TrackProbe]::Inspect($FFmpeg,$path,0,$start,$masks[$i])
 }
}

