using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace Revo;

// Keep COM notifications nonblocking. Open and close streams only on their
// owner threads. A Bluetooth profile switch can preserve the endpoint ID.
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
internal sealed class EndpointNotifications(Action<string?> signal):IMMNotificationClient
{
    public void OnDeviceAdded(string id)=>signal(null);
    public void OnDeviceRemoved(string id)=>signal(id);
    public void OnDeviceStateChanged(string id,DeviceState state)=>signal(id);
    public void OnDefaultDeviceChanged(DataFlow flow,Role role,string id)=>signal(null);
    public void OnPropertyValueChanged(string id,PropertyKey key)
    {
        var format=PropertyKeys.PKEY_AudioEngine_DeviceFormat;
        if(key.formatId==format.formatId&&key.propertyId==format.propertyId)signal(id);
    }
}
