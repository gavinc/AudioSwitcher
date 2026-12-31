using System;
using System.Runtime.InteropServices;

namespace FortyOne.AudioSwitcher.WindowsAudio
{
    // Core Audio declarations follow the Windows SDK ABI. Unused policy slots are
    // deliberately uncallable placeholders; only the explicitly declared methods are invoked.
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] internal class DeviceEnumeratorClass { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, uint mask, out IDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice device);
        void ReservedRegister(); void ReservedUnregister();
    }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevice
    {
        [PreserveSig] int Activate(ref Guid iid, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        [PreserveSig] int OpenPropertyStore(uint access, out IPropertyStore properties);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out uint state);
    }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISessionManager
    {
        void ReservedControl(); void ReservedVolume();
        [PreserveSig] int GetSessionEnumerator(out ISessionEnumerator sessions);
    }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISessionControl
    {
        [PreserveSig] int GetState(out int state);
        void Slot01(); void Slot02(); void Slot03(); void Slot04();
        void Slot05(); void Slot06(); void Slot07(); void Slot08();
        void Slot09(); void Slot10();
        [PreserveSig] int GetProcessId(out uint pid);
    }
    [StructLayout(LayoutKind.Sequential)] internal struct PropertyKey
    {
        internal Guid Format; internal uint Id;
        internal PropertyKey(string format, uint id) { Format = new Guid(format); Id = id; }
    }
    // This build is x64; PROPVARIANT includes the 16-byte counted-array union.
    [StructLayout(LayoutKind.Explicit, Size = 24)] internal struct PropertyValue
    {
        [FieldOffset(0)] internal ushort Type;
        [FieldOffset(8)] internal IntPtr Pointer;
    }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropertyValue value);
        void ReservedSetValue(); void ReservedCommit();
    }
    // Private Windows policy interface, also used by AudioSwitcher.AudioApi.
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] internal class DefaultPolicyClass { }
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDefaultPolicy
    {
        void Slot00(); void Slot01(); void Slot02(); void Slot03(); void Slot04();
        void Slot05(); void Slot06(); void Slot07(); void Slot08(); void Slot09();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string endpoint, int role);
    }

    // Private WinRT ABI: IInspectable's six entries precede 19 unused methods.
    // GUID and slot references are recorded in docs/WINDOWS_AUDIO.md.
    internal static class AppPolicyAbi
    {
        internal static readonly Guid Downlevel = new Guid("2A59116D-6C4F-45E0-A74F-707E3FEF9258");
        internal static readonly Guid Current = new Guid("AB3D4648-E242-459F-B02F-541C70306324");
        internal const int SetEndpointSlot = 25;
        internal const int GetEndpointSlot = 26;
    }
    internal static class NativeAudio
    {
        [DllImport("combase.dll")] internal static extern int RoInitialize(uint type);
        [DllImport("combase.dll")] internal static extern void RoUninitialize();
        [DllImport("combase.dll", CharSet = CharSet.Unicode)] internal static extern int WindowsCreateString(string value, uint length, out IntPtr handle);
        [DllImport("combase.dll")] internal static extern int WindowsDeleteString(IntPtr handle);
        [DllImport("combase.dll")] internal static extern IntPtr WindowsGetStringRawBuffer(IntPtr handle, out uint length);
        [DllImport("combase.dll")] internal static extern int RoGetActivationFactory(IntPtr name, ref Guid iid, out IntPtr factory);
        [DllImport("ole32.dll")] internal static extern int PropVariantClear(ref PropertyValue value);
        internal static void Check(int result, string operation)
        {
            if (result < 0) throw new InvalidOperationException(operation + " failed (HRESULT 0x" + result.ToString("X8") + ").", Marshal.GetExceptionForHR(result));
        }
        internal static void Release(object instance) { if (instance != null && Marshal.IsComObject(instance)) Marshal.ReleaseComObject(instance); }
    }
    internal sealed class AudioApartment : IDisposable
    {
        internal AudioApartment()
        { NativeAudio.Check(NativeAudio.RoInitialize(System.Threading.Thread.CurrentThread.GetApartmentState() == System.Threading.ApartmentState.STA ? 0u : 1u), "Initialize Windows audio"); }
        public void Dispose() { NativeAudio.RoUninitialize(); }
    }
    internal sealed class AudioString : IDisposable
    {
        internal IntPtr Handle;
        internal AudioString(string value) { if (value != null) NativeAudio.Check(NativeAudio.WindowsCreateString(value, (uint)value.Length, out Handle), "Create audio endpoint string"); }
        public void Dispose() { if (Handle != IntPtr.Zero) { NativeAudio.WindowsDeleteString(Handle); Handle = IntPtr.Zero; } }
    }
}
