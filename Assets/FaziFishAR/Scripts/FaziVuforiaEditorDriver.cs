using System;

namespace FaziRiver.AR
{
    // Vuforia loads the webcam driver by its filename. In Unity 6 Editor a UPM
    // native plugin can exist without being loaded or on Windows' search path.
    // Load that exact SDK file first, without copying DLLs or changing PATH.
    internal static class FaziVuforiaEditorDriver
    {
#if UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr GetModuleHandle(string name);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode, SetLastError=true)]
        static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
#endif
        internal static bool EnsureLoaded(out string error)
        {
            error=null;
#if UNITY_EDITOR_WIN
            if(GetModuleHandle("UnityDriver.dll")!=IntPtr.Zero) return true;
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.ptc.vuforia.engine/package.json");
            if(package==null) { error="Cannot resolve the installed Vuforia package."; return false; }
            string path=System.IO.Path.Combine(package.resolvedPath,"Vuforia/Plugins/Windows/x64/UnityDriver.dll");
            if(!System.IO.File.Exists(path)) { error="Missing Vuforia UnityDriver.dll: "+path; return false; }
            // LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_DEFAULT_DIRS.
            // Retain the module for the Editor process lifetime; avoid references
            // to native driver functions becoming invalid during a domain reload.
            if(LoadLibraryEx(path,IntPtr.Zero,0x00001100)==IntPtr.Zero)
            {
                int code=System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                error="UnityDriver.dll load failed (Windows "+code+"): "+new System.ComponentModel.Win32Exception(code).Message;
                return false;
            }
            UnityEngine.Debug.Log("Fazi AR: loaded the official Vuforia UnityDriver.dll from its resolved package path.");
#endif
            return true;
        }
    }
}
