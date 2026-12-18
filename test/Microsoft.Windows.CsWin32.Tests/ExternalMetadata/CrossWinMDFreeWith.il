// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
//
// Cleanup annotations naming a release method that is defined in another winmd (Windows.Win32.winmd,
// and for the Fwpm* methods, Windows.Wdk.winmd too) or in no winmd at all. Reproduces issue #1886.
// See also CrossWinMDFreeWithOther.il, which defines another HFOO released by the same method.
// Assemble with: ilasm /dll /output=CrossWinMDFreeWith.winmd CrossWinMDFreeWith.il

.assembly extern netstandard { .publickeytoken = (CC 7B 13 FF CD 2D DD 51) .ver 2:1:0:0 }
.assembly extern mscorlib { .publickeytoken = (B7 7A 5C 56 19 34 E0 89) .ver 4:0:0:0 }
.assembly extern Windows.Win32.winmd { .ver 0:0:0:0 }
.assembly CrossWinMDFreeWith { .ver 1:0:0:0 }
.module CrossWinMDFreeWith.winmd
.module extern crosswinmdfreewith.dll
.corflags 0x00000001

.class interface public auto ansi abstract import CrossWinMDFreeWith.IFreeWithResult
       implements [Windows.Win32.winmd]Windows.Win32.System.Com.IUnknown
{
  // {6A0F1C2E-1B3D-4E5F-8A9B-0C1D2E3F4A5B}
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.GuidAttribute::.ctor(uint32, uint16, uint16, uint8, uint8, uint8, uint8, uint8, uint8, uint8, uint8) = (01 00 2E 1C 0F 6A 3D 1B 5F 4E 8A 9B 0C 1D 2E 3F 4A 5B 00 00)

  // The out value type (PWSTR) is a typedef from Windows.Win32.winmd.
  .method public hidebysig newslot abstract virtual instance valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT
          GetName([out] valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.PWSTR* name) cil managed
  {
    .param [1]
    // [FreeWith("CoTaskMemFree")]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0D 43 6F 54 61 73 6B 4D 65 6D 46 72 65 65 00 00)
  }
}

.class interface public auto ansi abstract import CrossWinMDFreeWith.IMissingReleaseResult
       implements [Windows.Win32.winmd]Windows.Win32.System.Com.IUnknown
{
  // {8C3D5F2B-4E6A-4B7C-9DAE-1F2A3B4C5D6E}
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.GuidAttribute::.ctor(uint32, uint16, uint16, uint8, uint8, uint8, uint8, uint8, uint8, uint8, uint8) = (01 00 2B 5F 3D 8C 6A 4E 7C 4B 9D AE 1F 2A 3B 4C 5D 6E 00 00)

  .method public hidebysig newslot abstract virtual instance valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT
          GetName([out] valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.PWSTR* name) cil managed
  {
    .param [1]
    // [FreeWith("MissingFree")]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0B 4D 69 73 73 69 6E 67 46 72 65 65 00 00)
  }
}

// Inherits annotated members, such as GetDisplayName's [FreeWith("CoTaskMemFree")], from Windows.Win32.winmd.
.class interface public auto ansi abstract import CrossWinMDFreeWith.IDerivedJob
       implements [Windows.Win32.winmd]Windows.Win32.Networking.BackgroundIntelligentTransferService.IBackgroundCopyJob
{
  // {7B2C4E1A-3D5F-4A6B-8C9D-0E1F2A3B4C5D}
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.GuidAttribute::.ctor(uint32, uint16, uint16, uint8, uint8, uint8, uint8, uint8, uint8, uint8, uint8) = (01 00 1A 4E 2C 7B 5F 3D 6B 4A 8C 9D 0E 1F 2A 3B 4C 5D 00 00)

  .method public hidebysig newslot abstract virtual instance valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT
          Restart() cil managed
  {
  }
}

.class public sequential ansi sealed beforefieldinit CrossWinMDFreeWith.HFOO
       extends [netstandard]System.ValueType
{
  // [RAIIFree("CoTaskMemFree")]
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0D 43 6F 54 61 73 6B 4D 65 6D 46 72 65 65 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public void* Value
}

.class public sequential ansi sealed beforefieldinit CrossWinMDFreeWith.HMISSING
       extends [netstandard]System.ValueType
{
  // [RAIIFree("MissingFree")]
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 4D 69 73 73 69 6E 67 46 72 65 65 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public void* Value
}

.class public sequential ansi sealed beforefieldinit CrossWinMDFreeWith.ALLOCATED
       extends [netstandard]System.ValueType
{
  .field public int32 Size
}

.class public abstract auto ansi sealed beforefieldinit CrossWinMDFreeWith.Apis
       extends [netstandard]System.Object
{
  // The out value type (void*) is not a typedef from any winmd.
  .method public hidebysig static pinvokeimpl("crosswinmdfreewith.dll" nomangle winapi)
          int32 AllocateBuffer([out] void** buffer) cil managed
  {
    .param [1]
    // [RAIIFree("CoTaskMemFree")]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0D 43 6F 54 61 73 6B 4D 65 6D 46 72 65 65 00 00)
  }

  .method public hidebysig static pinvokeimpl("crosswinmdfreewith.dll" nomangle winapi)
          int32 CreateFoo([out] valuetype CrossWinMDFreeWith.HFOO* foo) cil managed
  {
  }

  .method public hidebysig static pinvokeimpl("crosswinmdfreewith.dll" nomangle winapi)
          valuetype CrossWinMDFreeWith.HFOO CreateFooMinusOne() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 FF FF FF FF FF FF FF FF 00 00)
  }

  .method public hidebysig static pinvokeimpl("crosswinmdfreewith.dll" nomangle winapi)
          int32 AcquireFooMinusOne([out] valuetype CrossWinMDFreeWith.HFOO* foo) cil managed
  {
    .param [1]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 FF FF FF FF FF FF FF FF 00 00)
  }

  .method public hidebysig static pinvokeimpl("crosswinmdfreewith.dll" nomangle winapi)
          valuetype CrossWinMDFreeWith.HFOO CreateFooBoth() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 FF FF FF FF FF FF FF FF 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  }

  .method public hidebysig static pinvokeimpl("crosswinmdfreewith.dll" nomangle winapi)
          int32 CreateMissing([out] valuetype CrossWinMDFreeWith.HMISSING* missing) cil managed
  {
  }

  // The released value (ALLOCATED*) points to a struct from this winmd.
  .method public hidebysig static pinvokeimpl("crosswinmdfreewith.dll" nomangle winapi)
          int32 AllocateStruct([out] valuetype CrossWinMDFreeWith.ALLOCATED** allocated) cil managed
  {
    .param [1]
    // [FreeWith("CoTaskMemFree")]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0D 43 6F 54 61 73 6B 4D 65 6D 46 72 65 65 00 00)
  }

  // FwpmEngineClose0 is defined in both Windows.Win32.winmd and Windows.Wdk.winmd. HANDLE is from Windows.Win32.winmd.
  .method public hidebysig static pinvokeimpl("crosswinmdfreewith.dll" nomangle winapi)
          int32 OpenEngine([out] valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HANDLE* engine) cil managed
  {
    .param [1]
    // [RAIIFree("FwpmEngineClose0")]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 10 46 77 70 6D 45 6E 67 69 6E 65 43 6C 6F 73 65 30 00 00)
  }

  // FwpmFreeMemory0 is defined in both Windows.Win32.winmd and Windows.Wdk.winmd. void* is from no winmd.
  .method public hidebysig static pinvokeimpl("crosswinmdfreewith.dll" nomangle winapi)
          int32 AllocateWfpMemory([out] void** buffer) cil managed
  {
    .param [1]
    // [FreeWith("FwpmFreeMemory0")]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0F 46 77 70 6D 46 72 65 65 4D 65 6D 6F 72 79 30 00 00)
  }
}
