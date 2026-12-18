// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Imaging;
using Windows.Win32.System.Com;
using Windows.Win32.System.WinRT.Graphics.Imaging;
using Windows.Win32.UI.Shell;

namespace GenerationSandbox.BuiltInCom.Tests;

/// <summary>
/// Runtime coverage for automatic Windows Runtime projection with built-in COM interop.
/// </summary>
[Trait("WindowsOnly", "true")]
public class AutoWinRTMarshallingBuiltInComTests
{
    private const int E_NOINTERFACE = unchecked((int)0x80004002);

    private static readonly Guid BHID_StorageItem = new(0x404e2109, 0x77d2, 0x4699, 0xa5, 0xa0, 0x4f, 0xdf, 0x10, 0xdb, 0x98, 0x37);
    private static readonly Guid IID_IShellItem = new(0x43826d1e, 0xe718, 0x42ee, 0xbc, 0x55, 0xa1, 0xe2, 0x61, 0xc3, 0x7b, 0xfe);

    /// <summary>
    /// Verifies that an inspectable COM output retains a callable built-in COM interface.
    /// </summary>
    [Fact]
    [Trait("TestCategory", "RequiresHardware")]
    public unsafe void BindToHandler_PreservesImportedComInterface()
    {
        IShellItem shellItem = CreateShellItem();
        Guid streamHandler = new(0x1cebb3ab, 0x7c10, 0x499a, 0xa4, 0x17, 0x92, 0xca, 0x16, 0xc4, 0xcb, 0x83);
        shellItem.BindToHandler<IStream>(null, streamHandler, out IStream stream);

        nint identity = Marshal.GetIUnknownForObject(stream);
        try
        {
            Guid inspectableIid = new("AF86E2E0-B12D-4C6A-9C5A-D7AA65101E90");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(identity, in inspectableIid, out nint inspectable));
            Marshal.Release(inspectable);
        }
        finally
        {
            Marshal.Release(identity);
        }

        byte[] buffer = new byte[8];
        stream.Read(buffer, out uint bytesRead);
        Assert.True(bytesRead > 0);

        Assert.Same(stream, ComOrWinRTObjectMarshaller.ConvertToManaged<IStream>((object)stream));
        Assert.Null(ComOrWinRTObjectMarshaller.ConvertToManaged<IStream>((nint)0));
        Assert.Null(ComOrWinRTObjectMarshaller.ConvertToManaged<IStream>((object)null!));
    }

    [Fact]
    [Trait("TestCategory", "RequiresHardware")]
    public void BindToHandler_ProjectsWindowsRuntimeInterface()
    {
        IShellItem shellItem = AutoWinRTMarshallingBuiltInComTests.CreateShellItem();

        shellItem.BindToHandler<IStorageItem>(null, BHID_StorageItem, out IStorageItem storageItem);

        Assert.Equal("win.ini", storageItem.Name, ignoreCase: true);
    }

    [Fact]
    [Trait("TestCategory", "RequiresHardware")]
    public void BindToHandler_ProjectsObjectAsWindowsRuntimeObject()
    {
        IShellItem shellItem = AutoWinRTMarshallingBuiltInComTests.CreateShellItem();

        shellItem.BindToHandler<object>(null, BHID_StorageItem, out object storageItem);

        IStorageItem projected = Assert.IsAssignableFrom<IStorageItem>(storageItem);
        Assert.Equal("win.ini", projected.Name, ignoreCase: true);
    }

    [Fact]
    [Trait("TestCategory", "RequiresHardware")]
    public void IInspectableDerivedFactory_ProjectsWindowsRuntimeOutput()
    {
        IWICBitmap wicBitmap = CreateWicBitmap(1, 1);
        ISoftwareBitmapNativeFactory softwareBitmapFactory = CreateSoftwareBitmapNativeFactory();

        softwareBitmapFactory.CreateFromWICBitmap(
            wicBitmap,
            false,
            out object softwareBitmapObject);

        using SoftwareBitmap softwareBitmap = Assert.IsType<SoftwareBitmap>(softwareBitmapObject);
        Assert.Equal(1, softwareBitmap.PixelWidth);
        Assert.Equal(1, softwareBitmap.PixelHeight);
    }

    /// <summary>
    /// Verifies that a runtime-class output requests its default interface and projects the result.
    /// </summary>
    [Fact]
    [Trait("TestCategory", "RequiresHardware")]
    public void IInspectableDerivedFactory_ProjectsWindowsRuntimeClass()
    {
        IWICBitmap wicBitmap = CreateWicBitmap(2, 3);
        ISoftwareBitmapNativeFactory softwareBitmapFactory = CreateSoftwareBitmapNativeFactory();

        softwareBitmapFactory.CreateFromWICBitmap(
            wicBitmap,
            false,
            out SoftwareBitmap softwareBitmap);

        using (softwareBitmap)
        {
            Assert.Equal(2, softwareBitmap.PixelWidth);
            Assert.Equal(3, softwareBitmap.PixelHeight);
            Assert.Equal(BitmapPixelFormat.Bgra8, softwareBitmap.BitmapPixelFormat);
            Assert.False(softwareBitmap.IsReadOnly);
        }
    }

    [Fact]
    public void IClassFactory_ManagedImplementerReturnsRequestedInterface()
    {
        Assert.SkipUnless(RuntimeInformation.IsOSPlatform(OSPlatform.Windows), "Test calls Windows-specific APIs");
        ManagedClassFactory factory = new();

        factory.CreateInstance<IClassFactory>(null, out IClassFactory result);
        result.LockServer(true);

        Assert.Equal(1, factory.CreateInstanceCallCount);
        Assert.Equal(1, factory.LockServerCallCount);
    }

    [Fact]
    public void IClassFactory_ManagedImplementerRejectsUnsupportedInterface()
    {
        Assert.SkipUnless(RuntimeInformation.IsOSPlatform(OSPlatform.Windows), "Test calls Windows-specific APIs");
        ManagedClassFactory factory = new();

        InvalidCastException exception = Assert.Throws<InvalidCastException>(() => factory.CreateInstance<IShellItem>(null, out _));

        Assert.Equal(E_NOINTERFACE, exception.HResult);
        Assert.Equal(1, factory.CreateInstanceCallCount);
    }

    private static IWICBitmap CreateWicBitmap(uint width, uint height)
    {
        PInvoke.CoCreateInstance<IWICImagingFactory>(
            PInvoke.CLSID_WICImagingFactory,
            null,
            CLSCTX.CLSCTX_INPROC_SERVER,
            out IWICImagingFactory imagingFactory).ThrowOnFailure();
        imagingFactory.CreateBitmap(
            width,
            height,
            PInvoke.GUID_WICPixelFormat32bppBGRA,
            WICBitmapCreateCacheOption.WICBitmapCacheOnLoad,
            out IWICBitmap wicBitmap);
        return wicBitmap;
    }

    private static ISoftwareBitmapNativeFactory CreateSoftwareBitmapNativeFactory()
    {
        PInvoke.CoCreateInstance<ISoftwareBitmapNativeFactory>(
            PInvoke.CLSID_SoftwareBitmapNativeFactory,
            null,
            CLSCTX.CLSCTX_INPROC_SERVER,
            out ISoftwareBitmapNativeFactory softwareBitmapFactory).ThrowOnFailure();
        return softwareBitmapFactory;
    }

    private static IShellItem CreateShellItem()
    {
        Assert.SkipUnless(RuntimeInformation.IsOSPlatform(OSPlatform.Windows), "Test calls Windows-specific APIs");
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "win.ini");
        Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(path, 0, in IID_IShellItem, out IShellItem shellItem));
        return shellItem;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(
        string path,
        nint bindContext,
        in Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItem shellItem);

    [ComVisible(true)]
    private sealed class ManagedClassFactory : IClassFactory
    {
        internal int CreateInstanceCallCount { get; private set; }

        internal int LockServerCallCount { get; private set; }

        public unsafe void CreateInstance(object pUnkOuter, Guid* riid, out void* ppvObject)
        {
            this.CreateInstanceCallCount++;
            ppvObject = ComOutPtr.FromManaged(this, in *riid);
        }

        public void LockServer(BOOL fLock) => this.LockServerCallCount++;
    }
}
