using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using FortyOne.AudioSwitcher.WindowsAudio;

namespace FortyOne.AudioSwitcher
{
    internal interface IWindowsAudioAdapter
    {
        List<Dictionary<string, string>> ReadDevices();
        void SetDefault(string endpoint);
        bool SetApplication(string application, string direction, string endpoint);
        List<string> ActiveMicrophoneApplications();
    }

    internal sealed class WindowsAudioAdapter : IWindowsAudioAdapter
    {
        private static readonly PropertyKey Friendly = new PropertyKey("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
        private static readonly PropertyKey Description = new PropertyKey("A45C254E-DF1C-4EFD-8020-67D146A850E0", 2);
        private static readonly PropertyKey Adapter = new PropertyKey("026E516E-B814-414B-83CD-856D6FEF4822", 2);
        private const int NotFound = unchecked((int)0x80070490);
        internal static int Flow(string direction)
        {
            if (direction == "Render") return 0;
            if (direction == "Capture") return 1;
            throw new ArgumentException("Choose Capture or Render.", "direction");
        }
        private static string Property(IPropertyStore store, PropertyKey key)
        {
            PropertyValue value;
            var result = store.GetValue(ref key, out value);
            try { NativeAudio.Check(result, "Read audio device property"); return value.Type == 31 && value.Pointer != IntPtr.Zero ? Marshal.PtrToStringUni(value.Pointer) : ""; }
            finally { NativeAudio.PropVariantClear(ref value); }
        }
        internal static string EndpointName(string friendly, string adapter, string description)
        {
            var suffix = " (" + adapter + ")";
            return !string.IsNullOrEmpty(friendly) && friendly.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
                ? friendly.Substring(0, friendly.Length - suffix.Length) : (!string.IsNullOrEmpty(friendly) ? friendly : description);
        }
        private static string DefaultId(IDeviceEnumerator enumerator, int flow, int role)
        {
            IDevice device;
            var hr = enumerator.GetDefaultAudioEndpoint(flow, role, out device);
            if (hr == NotFound) return null;
            NativeAudio.Check(hr, "Read Windows default device");
            try { string id; NativeAudio.Check(device.GetId(out id), "Read default endpoint identity"); return id; }
            finally { NativeAudio.Release(device); }
        }
        internal string GetDefault(int flow, int role)
        {
            using (var apartment = new AudioApartment()) {
                var enumerator = (IDeviceEnumerator)new DeviceEnumeratorClass();
                try { return DefaultId(enumerator, flow, role); }
                finally { NativeAudio.Release(enumerator); }
            }
        }
        public List<Dictionary<string, string>> ReadDevices()
        {
            using (var apartment = new AudioApartment()) {
                var enumerator = (IDeviceEnumerator)new DeviceEnumeratorClass();
                try {
                    var rows = new List<Dictionary<string, string>>();
                    for (int flow = 0; flow < 2; flow++) {
                        var defaults = Enumerable.Range(0, 3).Select(role => DefaultId(enumerator, flow, role)).ToArray();
                        IDeviceCollection collection;
                        NativeAudio.Check(enumerator.EnumAudioEndpoints(flow, 15, out collection), "Enumerate Windows audio devices");
                        try {
                            uint count; NativeAudio.Check(collection.GetCount(out count), "Count Windows audio devices");
                            for (uint index = 0; index < count; index++) {
                                IDevice device; NativeAudio.Check(collection.Item(index, out device), "Read Windows audio device");
                                try {
                                    string id; uint state;
                                    NativeAudio.Check(device.GetId(out id), "Read endpoint identity");
                                    NativeAudio.Check(device.GetState(out state), "Read endpoint availability");
                                    IPropertyStore store; NativeAudio.Check(device.OpenPropertyStore(0, out store), "Open endpoint properties");
                                    try {
                                        var adapter = Property(store, Adapter);
                                        var direction = flow == 0 ? "Render" : "Capture";
                                        rows.Add(new Dictionary<string,string> {
                                            {"Type", "Device"}, {"Item ID", id}, {"Direction", direction}, {"Device Name", adapter},
                                            {"Name", EndpointName(Property(store, Friendly), adapter, Property(store, Description))},
                                            {"Device State", state == 1 ? "Active" : state == 2 ? "Disabled" : state == 4 ? "Not Present" : "Unplugged"},
                                            {"Default", defaults[0] == id ? direction : ""},
                                            {"Default Multimedia", defaults[1] == id ? direction : ""},
                                            {"Default Communications", defaults[2] == id ? direction : ""}
                                        });
                                    } finally { NativeAudio.Release(store); }
                                } finally { NativeAudio.Release(device); }
                            }
                        } finally { NativeAudio.Release(collection); }
                    }
                    return rows;
                } finally { NativeAudio.Release(enumerator); }
            }
        }
        public List<string> ActiveMicrophoneApplications()
        {
            var applications = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var apartment = new AudioApartment()) {
                var enumerator = (IDeviceEnumerator)new DeviceEnumeratorClass();
                try {
                    IDeviceCollection devices;
                    NativeAudio.Check(enumerator.EnumAudioEndpoints(1, 1, out devices), "Enumerate capture endpoints");
                    try {
                        uint count; NativeAudio.Check(devices.GetCount(out count), "Count capture endpoints");
                        for (uint i = 0; i < count; i++) {
                            IDevice device; NativeAudio.Check(devices.Item(i, out device), "Read capture endpoint");
                            try {
                                object manager = null;
                                var iid = typeof(ISessionManager).GUID;
                                var hr = device.Activate(ref iid, 23, IntPtr.Zero, out manager);
                                try {
                                    if (hr < 0) continue; // disconnected endpoints can disappear during enumeration
                                    ISessionEnumerator sessions;
                                    NativeAudio.Check(((ISessionManager)manager).GetSessionEnumerator(out sessions), "Read capture sessions");
                                    try {
                                        int sessionCount; NativeAudio.Check(sessions.GetCount(out sessionCount), "Count capture sessions");
                                        for (int j = 0; j < sessionCount; j++) {
                                            object session; NativeAudio.Check(sessions.GetSession(j, out session), "Read capture session");
                                            try {
                                                var control = (ISessionControl)session;
                                                int state; uint pid;
                                                if (control.GetState(out state) < 0 || state != 1 || control.GetProcessId(out pid) < 0 || pid == 0) continue;
                                                try { using (var process = Process.GetProcessById((int)pid)) applications.Add(process.ProcessName + ".exe"); }
                                                catch (ArgumentException) { } // process ended while the session was read
                                            } finally { NativeAudio.Release(session); }
                                        }
                                    } finally { NativeAudio.Release(sessions); }
                                } finally { NativeAudio.Release(manager); }
                            } finally { NativeAudio.Release(device); }
                        }
                    } finally { NativeAudio.Release(devices); }
                } finally { NativeAudio.Release(enumerator); }
            }
            return applications.OrderBy(name => name).ToList();
        }

        internal void SetDefaultRole(string endpoint, int role)
        {
            if (string.IsNullOrEmpty(endpoint) || role < 0 || role > 2) throw new ArgumentException("A Windows endpoint and valid role are required.");
            using (var apartment = new AudioApartment()) {
                var policy = (IDefaultPolicy)new DefaultPolicyClass();
                try { NativeAudio.Check(policy.SetDefaultEndpoint(endpoint, role), "Set Windows default device"); }
                finally { NativeAudio.Release(policy); }
            }
        }
        public void SetDefault(string endpoint)
        { for (int role = 0; role < 3; role++) SetDefaultRole(endpoint, role); }
        public bool SetApplication(string application, string direction, string endpoint)
        {
            if (!ApplicationRouting.ValidApplication(application)) throw new ArgumentException("An executable filename is required.");
            int flow = Flow(direction);
            var processes = Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(application));
            try {
                if (processes.Length == 0) return false;
                var applied = false;
                using (var policy = new ApplicationAudioPolicy()) {
                    foreach (var process in processes) {
                        try {
                            if (process.HasExited) continue;
                            for (int role = 0; role < 3; role++) policy.Set((uint)process.Id, flow, role, endpoint);
                            applied = true;
                        } catch (AudioSessionNotReadyException) { /* Windows has no audio identity for this process yet. */ }
                    }
                }
                return applied;
            } finally { foreach (var process in processes) process.Dispose(); }
        }
        internal string GetApplication(uint pid, int flow, int role)
        { using (var policy = new ApplicationAudioPolicy()) return policy.Get(pid, flow, role); }
        internal void SetApplicationRole(uint pid, int flow, int role, string endpoint)
        { using (var policy = new ApplicationAudioPolicy()) policy.Set(pid, flow, role, endpoint); }
    }

    internal sealed class AudioSessionNotReadyException : InvalidOperationException
    { internal AudioSessionNotReadyException() : base("Windows has no application audio identity yet (HRESULT 0x80070057). Start audio in the application and retry.") { } }

    internal sealed class ApplicationAudioPolicy : IDisposable
    {
        private readonly AudioApartment apartment;
        private IntPtr factory;
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int SetEndpoint(IntPtr self, uint pid, int flow, int role, IntPtr endpoint);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetEndpoint(IntPtr self, uint pid, int flow, int role, out IntPtr endpoint);
        private SetEndpoint setEndpoint;
        private GetEndpoint getEndpoint;
        private const string Prefix = @"\\?\SWD#MMDEVAPI#";
        private const string RenderSuffix = "#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
        private const string CaptureSuffix = "#{2eef81be-33fa-4800-9670-1cd474972c3f}";
        internal ApplicationAudioPolicy()
        {
            apartment = new AudioApartment();
            try {
                using (var name = new AudioString("Windows.Media.Internal.AudioPolicyConfig")) {
                    var iid = AppPolicyAbi.Downlevel;
                    int result = NativeAudio.RoGetActivationFactory(name.Handle, ref iid, out factory);
                    if (result < 0) {
                        if (factory != IntPtr.Zero) Marshal.Release(factory); factory = IntPtr.Zero;
                        iid = AppPolicyAbi.Current;
                        result = NativeAudio.RoGetActivationFactory(name.Handle, ref iid, out factory);
                        if (result < 0) throw new NotSupportedException("Per-application audio preferences are unavailable on this Windows version (HRESULT 0x" + result.ToString("X8") + "). Windows default-device rules remain available.");

                    }
                }
                var table = Marshal.ReadIntPtr(factory);
                setEndpoint = (SetEndpoint)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table, AppPolicyAbi.SetEndpointSlot * IntPtr.Size), typeof(SetEndpoint));
                getEndpoint = (GetEndpoint)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table, AppPolicyAbi.GetEndpointSlot * IntPtr.Size), typeof(GetEndpoint));
            } catch { Dispose(); throw; }
        }
        internal static string Pack(string endpoint, int flow)
        {
            if (flow != 0 && flow != 1) throw new ArgumentException("Invalid audio direction.");
            if (string.IsNullOrEmpty(endpoint)) return null;
            if (!System.Text.RegularExpressions.Regex.IsMatch(endpoint, @"^\{0\.0\.[01]\.00000000\}\.\{[0-9a-fA-F-]{36}\}$")) throw new ArgumentException("Invalid Windows audio endpoint identity.");
            Guid endpointGuid;
            if (!Guid.TryParseExact(endpoint.Substring(endpoint.LastIndexOf('.') + 1), "B", out endpointGuid)) throw new ArgumentException("Invalid endpoint GUID.");
            if (!endpoint.StartsWith(flow == 0 ? "{0.0.0." : "{0.0.1.", StringComparison.Ordinal)) throw new ArgumentException("Endpoint direction does not match the application rule.");
            return Prefix + endpoint + (flow == 0 ? RenderSuffix : CaptureSuffix);
        }
        internal static string Unpack(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            if (value.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) value = value.Substring(Prefix.Length);
            foreach (var suffix in new[] { RenderSuffix, CaptureSuffix }) if (value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) value = value.Substring(0, value.Length - suffix.Length);
            return value;
        }
        internal void Set(uint pid, int flow, int role, string endpoint)
        {
            using (var value = new AudioString(Pack(endpoint, flow))) {
                var result = setEndpoint(factory, pid, flow, role, value.Handle);
                if (result == unchecked((int)0x80070057)) throw new AudioSessionNotReadyException();
                NativeAudio.Check(result, "Set application audio preference");
            }
            var actual = Get(pid, flow, role);
            if (!string.Equals(actual, string.IsNullOrEmpty(endpoint) ? null : endpoint, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Windows did not retain the requested application audio preference.");
        }
        internal string Get(uint pid, int flow, int role)
        {
            IntPtr value;
            int result = getEndpoint(factory, pid, flow, role, out value);
            try {
                if (result == unchecked((int)0x80070057)) throw new AudioSessionNotReadyException();
                NativeAudio.Check(result, "Read application audio preference");
                uint length; var buffer = NativeAudio.WindowsGetStringRawBuffer(value, out length);
                return Unpack(buffer == IntPtr.Zero ? null : Marshal.PtrToStringUni(buffer, checked((int)length)));
            } finally { if (value != IntPtr.Zero) NativeAudio.WindowsDeleteString(value); }
        }
        private bool disposed;
        public void Dispose() { if (disposed) return; disposed = true; if (factory != IntPtr.Zero) Marshal.Release(factory); factory = IntPtr.Zero; apartment.Dispose(); }
    }
}
