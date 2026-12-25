using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wasapi.CoreAudioApi.Interfaces;

namespace Revo;

// OS application mix, independent of both the selected monitor and the default
// audio device. Exclude only the recorder and its own encoder subprocesses.
internal static class ProcessLoopback
{
    internal static bool Supported => OperatingSystem.IsWindowsVersionAtLeast(10,0,20348);
    [StructLayout(LayoutKind.Explicit,Size=24)]
    struct BlobVariant // PROPVARIANT with VT_BLOB, win-x64
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public int Size;
        [FieldOffset(16)] public IntPtr Data;
    }
    [DllImport("Mmdevapi.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]
    static extern int ActivateAudioInterfaceAsync(string device,ref Guid iid,ref BlobVariant parameters,
        IActivateAudioInterfaceCompletionHandler callback,out IActivateAudioInterfaceAsyncOperation operation);

    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    public sealed class Activation : IActivateAudioInterfaceCompletionHandler
    {
        internal readonly TaskCompletionSource<AudioClient> Result=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void ActivateCompleted(IActivateAudioInterfaceAsyncOperation operation)
        {
            try {
                operation.GetActivateResult(out int hr,out object result);
                Marshal.ThrowExceptionForHR(hr);
                Result.TrySetResult(new AudioClient((IAudioClient)result));
            } catch(Exception error){Result.TrySetException(error);}
        }
    }

    internal static AudioClient Open()
    {
        var callback=new Activation();
        var iid=typeof(IAudioClient).GUID;
        var args=new BlobVariant{Type=65,Size=12,Data=Marshal.AllocHGlobal(12)};
        try {
            // AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK, PID, EXCLUDE_TARGET_PROCESS_TREE
            Marshal.Copy(new int[]{1,Environment.ProcessId,1},0,args.Data,3);
            Marshal.ThrowExceptionForHR(ActivateAudioInterfaceAsync(@"VAD\Process_Loopback",ref iid,ref args,
                callback,out var operation));
            try {
                return callback.Result.Task.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
            } catch(TimeoutException) {
                _=callback.Result.Task.ContinueWith(t=>{
                    if(t.IsCompletedSuccessfully)t.Result.Dispose();
                    else _=t.Exception;
                },TaskScheduler.Default);
                throw;
            } finally {GC.KeepAlive(operation);}
        } finally {Marshal.FreeHGlobal(args.Data);}
    }
}
