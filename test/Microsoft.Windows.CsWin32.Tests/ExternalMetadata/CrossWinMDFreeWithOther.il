// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
//
// Defines types with the same names as CrossWinMDFreeWith.HFOO and CrossWinMDFreeWith.ALLOCATED, released
// by the same method from Windows.Win32.winmd, so their SafeHandles must get different names.
// Assemble with: ilasm /dll /output=CrossWinMDFreeWithOther.winmd CrossWinMDFreeWithOther.il

.assembly extern netstandard { .publickeytoken = (CC 7B 13 FF CD 2D DD 51) .ver 2:1:0:0 }
.assembly extern mscorlib { .publickeytoken = (B7 7A 5C 56 19 34 E0 89) .ver 4:0:0:0 }
.assembly extern Windows.Win32.winmd { .ver 0:0:0:0 }
.assembly CrossWinMDFreeWithOther { .ver 1:0:0:0 }
.module CrossWinMDFreeWithOther.winmd
.module extern crosswinmdfreewithother.dll
.corflags 0x00000001

.class public sequential ansi sealed beforefieldinit CrossWinMDFreeWithOther.HFOO
       extends [netstandard]System.ValueType
{
  // [RAIIFree("CoTaskMemFree")]
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0D 43 6F 54 61 73 6B 4D 65 6D 46 72 65 65 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public void* Value
}

.class public sequential ansi sealed beforefieldinit CrossWinMDFreeWithOther.ALLOCATED
       extends [netstandard]System.ValueType
{
  .field public int32 Size
}

.class public abstract auto ansi sealed beforefieldinit CrossWinMDFreeWithOther.Apis
       extends [netstandard]System.Object
{
  .method public hidebysig static pinvokeimpl("crosswinmdfreewithother.dll" nomangle winapi)
          int32 CreateOtherFoo([out] valuetype CrossWinMDFreeWithOther.HFOO* foo) cil managed
  {
  }

  .method public hidebysig static pinvokeimpl("crosswinmdfreewithother.dll" nomangle winapi)
          int32 AllocateOtherStruct([out] valuetype CrossWinMDFreeWithOther.ALLOCATED** allocated) cil managed
  {
    .param [1]
    // [FreeWith("CoTaskMemFree")]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0D 43 6F 54 61 73 6B 4D 65 6D 46 72 65 65 00 00)
  }
}
