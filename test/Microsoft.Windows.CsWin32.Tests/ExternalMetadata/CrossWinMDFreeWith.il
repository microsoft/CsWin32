// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
//
// Contextual cleanup annotations naming a release method (CoTaskMemFree) that is defined in
// Windows.Win32.winmd rather than in this winmd. Reproduces issue #1886.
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
}
