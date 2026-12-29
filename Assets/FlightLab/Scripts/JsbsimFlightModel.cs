using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace LowPolyAirCombat
{
    internal sealed class JsbsimFlightModel : IDisposable
    {
        internal const float StartHeight = 2.42f;
        private const string Library = "FlightLabJSBSim";
        private const double NativeStep = 0.01;
        private readonly Vector3 origin;
        private readonly LayerMask groundMask;
        private readonly SampleGround groundCallback;
        private IntPtr handle;
        private double remainder;

        [StructLayout(LayoutKind.Sequential)]
        internal struct State
        {
            private double east, up, north, velocityEast, velocityUp, velocityNorth;
            private double roll, pitch, heading, calibratedKnots, alpha;
            private int grounded, stallWarning;

            internal Vector3 Offset => new((float)east, (float)up, (float)north);
            internal Vector3 Velocity => new((float)velocityEast, (float)velocityUp, (float)velocityNorth);
            internal Quaternion Attitude => Quaternion.AngleAxis((float)heading * Mathf.Rad2Deg, Vector3.up) *
                Quaternion.AngleAxis(-(float)pitch * Mathf.Rad2Deg, Vector3.right) *
                Quaternion.AngleAxis(-(float)roll * Mathf.Rad2Deg, Vector3.forward);
            internal float CalibratedKnots => Mathf.Max(0f, (float)calibratedKnots);
            internal bool Grounded => grounded != 0;
            internal bool StallWarning => stallWarning != 0 || (Math.Abs(alpha) > 0.34 && calibratedKnots > 40.0);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Ground
        {
            internal double Height, NormalX, NormalY, NormalZ;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SampleGround(double east, double north, out Ground ground);

        private static string DataRoot => Path.Combine(Application.streamingAssetsPath, "JSBSim");

        internal static bool IsAvailable()
        {
            if (!File.Exists(Path.Combine(DataRoot, "aircraft", "f15", "f15.xml")))
                return false;
            try { return Version() != IntPtr.Zero; }
            catch (DllNotFoundException) { return false; }
            catch (BadImageFormatException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
        }

        internal JsbsimFlightModel(Vector3 runwayOrigin, LayerMask ground)
        {
            origin = runwayOrigin;
            groundMask = ground;
            groundCallback = QueryGround;
            Check(Create(DataRoot, "f15", groundCallback, out handle));
        }

        internal State Reset(float heading)
        {
            remainder = 0.0;
            Check(ResetNative(handle, StartHeight, heading, 0.0, 0.0, 0.0, out var state));
            return state;
        }

        internal State Advance(FlightControls input, float throttle, bool gearDown, float time)
        {
            remainder += time;
            int ticks = (int)((remainder + 1e-7) / NativeStep);
            remainder = Math.Max(0.0, remainder - ticks * NativeStep);
            Check(Step(handle, ticks, input.Pitch, input.Roll, input.Yaw, throttle,
                input.Brake ? 1 : 0, gearDown ? 1 : 0, out var state));
            return state;
        }

        public void Dispose()
        {
            if (handle == IntPtr.Zero)
                return;
            Destroy(handle);
            handle = IntPtr.Zero;
        }

        private int QueryGround(double east, double north, out Ground ground)
        {
            Vector3 point = origin + new Vector3((float)east, 10000f, (float)north);
            if (Physics.Raycast(point, Vector3.down, out var hit, 20000f, groundMask, QueryTriggerInteraction.Ignore))
            {
                ground = new Ground { Height = hit.point.y - origin.y, NormalX = hit.normal.x,
                    NormalY = hit.normal.y, NormalZ = hit.normal.z };
                return 1;
            }
            ground = default;
            return 0;
        }

        private static void Check(int succeeded)
        {
            if (succeeded == 0)
                throw new InvalidOperationException("JSBSim: " + Marshal.PtrToStringUTF8(Error()));
        }

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "fl_version")]
        private static extern IntPtr Version();

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "fl_error")]
        private static extern IntPtr Error();

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "fl_create")]
        private static extern int Create([MarshalAs(UnmanagedType.LPUTF8Str)] string path,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string model, SampleGround ground, out IntPtr aircraft);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "fl_destroy")]
        private static extern void Destroy(IntPtr aircraft);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "fl_reset")]
        private static extern int ResetNative(IntPtr aircraft, double height, double heading, double speed,
            double pitch, double throttle, out State state);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "fl_step")]
        private static extern int Step(IntPtr aircraft, int ticks, double pitch, double roll, double yaw,
            double throttle, int brake, int gear, out State state);
    }
}
