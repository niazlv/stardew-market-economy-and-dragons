// Fires before the game itself (DOTNET_STARTUP_HOOKS): tells macOS the program has no Dock icon. Not LSBackgroundOnly: macOS holds back a purely background app, and the game loads eight times longer.
using System; using System.Runtime.InteropServices;
internal static class StartupHook
{
    const string ObjC = "/usr/lib/libobjc.A.dylib";
    [DllImport(ObjC)] static extern IntPtr objc_getClass(string name);
    [DllImport(ObjC)] static extern IntPtr sel_registerName(string name);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr self, IntPtr sel);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr self, IntPtr sel, string text);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern void Send(IntPtr self, IntPtr sel, IntPtr value, IntPtr key);

    public static void Initialize()
    {
        try
        {
            NativeLibrary.Load("/System/Library/Frameworks/Foundation.framework/Foundation"); IntPtr Text(string s) => Send(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), s);
            var info = Send(Send(objc_getClass("NSBundle"), sel_registerName("mainBundle")), sel_registerName("infoDictionary")); Send(info, sel_registerName("setObject:forKey:"), Text("1"), Text("LSUIElement"));
        }
        catch (Exception x) { Console.Error.WriteLine("Quiet: " + x.Message); }
    }
}
