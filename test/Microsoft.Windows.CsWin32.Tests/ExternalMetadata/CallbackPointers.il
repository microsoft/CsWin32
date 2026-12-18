// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
//
// Callback table indirection, as used by RPC_DISPATCH_TABLE.DispatchTable.
// Assemble with: ilasm /dll /output=CallbackPointers.winmd CallbackPointers.il

.assembly extern mscorlib { .publickeytoken = (B7 7A 5C 56 19 34 E0 89) .ver 4:0:0:0 }
.assembly Windows.Win32 { .ver 1:0:0:0 }
.module CallbackPointers.winmd
.corflags 0x00000001

.class public auto ansi sealed Windows.Win32.Test.DISPATCH_FUNCTION
       extends [mscorlib]System.MulticastDelegate
{
  .custom instance void [mscorlib]System.Runtime.InteropServices.UnmanagedFunctionPointerAttribute::.ctor(valuetype [mscorlib]System.Runtime.InteropServices.CallingConvention) = (01 00 03 00 00 00 00 00)
  .method public hidebysig specialname rtspecialname instance void .ctor(object target, native int 'method') runtime managed { }
  .method public hidebysig newslot virtual instance void Invoke(int32* message) runtime managed { }
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Test.DISPATCH_TABLE
       extends [mscorlib]System.ValueType
{
  .field public class Windows.Win32.Test.DISPATCH_FUNCTION* DispatchTable
  .field public class Windows.Win32.Test.DISPATCH_FUNCTION** IndirectDispatchTable
}

.class public auto ansi sealed Windows.Win32.Test.CALLBACK_RECEIVER
       extends [mscorlib]System.MulticastDelegate
{
  .custom instance void [mscorlib]System.Runtime.InteropServices.UnmanagedFunctionPointerAttribute::.ctor(valuetype [mscorlib]System.Runtime.InteropServices.CallingConvention) = (01 00 03 00 00 00 00 00)
  .method public hidebysig specialname rtspecialname instance void .ctor(object target, native int 'method') runtime managed { }
  .method public hidebysig newslot virtual instance void Invoke(class Windows.Win32.Test.DISPATCH_FUNCTION* callbacks) runtime managed { }
}
