using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ArHunt
{
    // ARCore depth uses TEXTURE_NORMALIZED, whereas camera CPU pixels use
    // IMAGE_NORMALIZED. Their crops can differ even in the same frame.
    public sealed class ArCameraImageMapping
    {
        readonly float[] corners = { 0, 0, 1, 0, 0, 1 };
        readonly float[] mapped = new float[6];
        Vector2 origin,
            right,
            up;

        [StructLayout(LayoutKind.Sequential)]
        struct NativeHandle
        {
            public int version;
            public IntPtr pointer;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        [DllImport("arcore_sdk_c")]
        static extern void ArFrame_transformCoordinates2d(
            IntPtr session,
            IntPtr frame,
            int inputType,
            int count,
            [In] float[] input,
            int outputType,
            [Out] float[] output
        );
#endif

        public bool Update(ARSession session, ARCameraManager manager, Camera camera)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (session.subsystem == null || manager.subsystem == null)
                return false;
            var parameters = new XRCameraParams
            {
                zNear = camera.nearClipPlane,
                zFar = camera.farClipPlane,
                screenWidth = Screen.width,
                screenHeight = Screen.height,
                screenOrientation = Screen.orientation,
            };
            if (
                !manager.subsystem.TryGetLatestFrame(parameters, out var frame)
                || frame.nativePtr == IntPtr.Zero
                || session.subsystem.nativePtr == IntPtr.Zero
            )
                return false;
            var nativeSession = Marshal.PtrToStructure<NativeHandle>(session.subsystem.nativePtr);
            var nativeFrame = Marshal.PtrToStructure<NativeHandle>(frame.nativePtr);
            if (
                nativeSession.version != 1
                || nativeFrame.version != 1
                || nativeSession.pointer == IntPtr.Zero
                || nativeFrame.pointer == IntPtr.Zero
            )
                return false;
            // ArCoordinates2dType: TEXTURE_NORMALIZED=1, IMAGE_NORMALIZED=3.
            ArFrame_transformCoordinates2d(nativeSession.pointer, nativeFrame.pointer, 1, 3, corners, 3, mapped);
            origin = new Vector2(mapped[0], mapped[1]);
            right = new Vector2(mapped[2], mapped[3]) - origin;
            up = new Vector2(mapped[4], mapped[5]) - origin;
            return right.sqrMagnitude > .0001f && up.sqrMagnitude > .0001f;
#else
            return false;
#endif
        }

        public Vector2 CameraUv(Vector2 depthUv) => origin + right * depthUv.x + up * depthUv.y;
    }
}
