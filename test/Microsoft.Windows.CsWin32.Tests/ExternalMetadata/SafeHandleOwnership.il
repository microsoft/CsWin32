// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
//
// Contextual ownership without type-level RAIIFree, including exact native types,
// incompatible cleanup, cleanup requiring caller-supplied context, cleanup returning BOOLEAN,
// and producer-only GDI ownership with an AlsoUsableFor cleanup conversion.
// Assemble with: ilasm /dll /output=SafeHandleOwnership.winmd SafeHandleOwnership.il

.assembly extern netstandard { .publickeytoken = (CC 7B 13 FF CD 2D DD 51) .ver 2:1:0:0 }
.assembly extern mscorlib { .publickeytoken = (B7 7A 5C 56 19 34 E0 89) .ver 4:0:0:0 }
.assembly extern Windows.Win32.winmd { .ver 0:0:0:0 }
.assembly Windows.Win32 { .ver 1:0:0:0 }
.module SafeHandleOwnership.winmd
.module extern fixture.dll
.corflags 0x00000001

.class public sequential ansi sealed beforefieldinit Windows.Win32.Foundation.HANDLE
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public void* Value
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Other.HANDLE
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public void* Value
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Foundation.BOOLEAN
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .field public uint8 Value
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Test.RESOURCE_A
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public void* Value
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Test.RESOURCE_B
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public void* Value
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Test.UNSIGNED_RESOURCE
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public native unsigned int Value
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Test.UNSIGNED32_RESOURCE
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public uint32 Value
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Test.DUPLICATE_RESOURCE
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public void* Value
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Other.DUPLICATE_RESOURCE
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public void* Value
}

.class public abstract auto autochar sealed beforefieldinit Windows.Win32.Test.Apis
       extends [netstandard]System.Object
{
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void FreeShared(void* resource) cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void FreeOtherResource(valuetype Windows.Win32.Test.RESOURCE_B resource) cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          bool FreeContext(valuetype Windows.Win32.Test.RESOURCE_A resource, int32 context) cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void FreeUnsigned(valuetype Windows.Win32.Test.UNSIGNED_RESOURCE resource) cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void FreeUnsigned32(valuetype Windows.Win32.Test.UNSIGNED32_RESOURCE resource) cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Foundation.BOOLEAN FreeBoolean(valuetype Windows.Win32.Test.RESOURCE_A resource) cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void ConsumeResource([in] valuetype Windows.Win32.Test.RESOURCE_A resource) cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void ConsumeHandle([in] valuetype Windows.Win32.Foundation.HANDLE resource) cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void ConsumeOtherHandle([in] valuetype Windows.Win32.Other.HANDLE resource) cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void ConsumePointer([in] void* resource) cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void ConsumeGuid([in] valuetype [netstandard]System.Guid resource) cil managed { }
}

.class public abstract auto autochar sealed beforefieldinit Windows.Win32.Test.RAIIFree.Apis
       extends [netstandard]System.Object
{
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.RESOURCE_A CreateResource() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.RESOURCE_B CreateOtherResource() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void* CreatePointer() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          int32 AcquirePointer([out] void** resource) cil managed
  {
    .param [1]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          int32 AcquireResource([out] valuetype Windows.Win32.Test.RESOURCE_A* resource) cil managed
  {
    .param [1]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.RESOURCE_A IncorrectCleanup() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 11 46 72 65 65 4F 74 68 65 72 52 65 73 6F 75 72 63 65 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.RESOURCE_A CreateWithContext() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 46 72 65 65 43 6F 6E 74 65 78 74 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.UNSIGNED_RESOURCE CreateUnsigned() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0C 46 72 65 65 55 6E 73 69 67 6E 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.UNSIGNED32_RESOURCE CreateUnsigned32() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0E 46 72 65 65 55 6E 73 69 67 6E 65 64 33 32 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.DUPLICATE_RESOURCE CreateDuplicate() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Other.DUPLICATE_RESOURCE CreateOtherDuplicate() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.RESOURCE_A CreateBooleanResource() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 46 72 65 65 42 6F 6F 6C 65 61 6E 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Foundation.BOOLEAN AcquireBooleanResource([out] valuetype Windows.Win32.Test.RESOURCE_A* resource) cil managed
  {
    .param [1]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 46 72 65 65 42 6F 6F 6C 65 61 6E 00 00)
  }
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Test.InvalidValues.RESOURCE
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 09 46 72 65 65 54 79 70 65 64 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 FF FF FF FF FF FF FF FF 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public void* Value
}

.class public abstract auto autochar sealed beforefieldinit Windows.Win32.Test.InvalidValues.Apis
       extends [netstandard]System.Object
{
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void FreeInvalid(void* resource) cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void FreeTyped(valuetype Windows.Win32.Test.InvalidValues.RESOURCE resource) cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          bool CloseHandle(valuetype Windows.Win32.Foundation.HANDLE resource) cil managed { }

  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void* CreatePointerBoth() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 46 72 65 65 49 6E 76 61 6C 69 64 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 FF FF FF FF FF FF FF FF 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          int32 AcquirePointerBoth([out] void** resource) cil managed
  {
    .param [1]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 46 72 65 65 49 6E 76 61 6C 69 64 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 FF FF FF FF FF FF FF FF 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void* CreatePointerBothReordered() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0B 46 72 65 65 49 6E 76 61 6C 69 64 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 FF FF FF FF FF FF FF FF 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 FF FF FF FF FF FF FF FF 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void* CreatePointerMinusOne() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 46 72 65 65 49 6E 76 61 6C 69 64 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 FF FF FF FF FF FF FF FF 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void* CreatePointerLegacy() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 46 72 65 65 49 6E 76 61 6C 69 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          int32 AcquirePointerMinusOne([out] void** resource) cil managed
  {
    .param [1]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 46 72 65 65 49 6E 76 61 6C 69 64 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 FF FF FF FF FF FF FF FF 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          int32 AcquirePointerLegacy([out] void** resource) cil managed
  {
    .param [1]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 46 72 65 65 49 6E 76 61 6C 69 64 00 00)
  }

  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.InvalidValues.RESOURCE CreateResourceZero() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          int32 AcquireResourceZero([out] valuetype Windows.Win32.Test.InvalidValues.RESOURCE* resource) cil managed
  {
    .param [1]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.InvalidValues.RESOURCE CreateResourceLegacy() cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          int32 AcquireResourceLegacy([out] valuetype Windows.Win32.Test.InvalidValues.RESOURCE* resource) cil managed { }

  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Foundation.HANDLE CreateHandleZero() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 43 6C 6F 73 65 48 61 6E 64 6C 65 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          int32 AcquireHandleZero([out] valuetype Windows.Win32.Foundation.HANDLE* resource) cil managed
  {
    .param [1]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 43 6C 6F 73 65 48 61 6E 64 6C 65 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Foundation.HANDLE CreateHandleBoth() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 43 6C 6F 73 65 48 61 6E 64 6C 65 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 FF FF FF FF FF FF FF FF 00 00)
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Foundation.HANDLE CreateHandleLegacy() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0B 43 6C 6F 73 65 48 61 6E 64 6C 65 00 00)
  }
}

.class public abstract auto autochar sealed beforefieldinit Windows.Win32.Test.FreeWith.Apis
       extends [netstandard]System.Object
{
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.RESOURCE_A CreateResource() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.RESOURCE_B CreateOtherResource() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          void* CreatePointer() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          int32 AcquirePointer([out] void** resource) cil managed
  {
    .param [1]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          int32 AcquireResource([out] valuetype Windows.Win32.Test.RESOURCE_A* resource) cil managed
  {
    .param [1]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.RESOURCE_A IncorrectCleanup() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 11 46 72 65 65 4F 74 68 65 72 52 65 73 6F 75 72 63 65 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.RESOURCE_A CreateWithContext() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0B 46 72 65 65 43 6F 6E 74 65 78 74 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.UNSIGNED_RESOURCE CreateUnsigned() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0C 46 72 65 65 55 6E 73 69 67 6E 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.UNSIGNED32_RESOURCE CreateUnsigned32() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0E 46 72 65 65 55 6E 73 69 67 6E 65 64 33 32 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.DUPLICATE_RESOURCE CreateDuplicate() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Other.DUPLICATE_RESOURCE CreateOtherDuplicate() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0A 46 72 65 65 53 68 61 72 65 64 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.RESOURCE_A CreateBooleanResource() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0B 46 72 65 65 42 6F 6F 6C 65 61 6E 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Foundation.BOOLEAN AcquireBooleanResource([out] valuetype Windows.Win32.Test.RESOURCE_A* resource) cil managed
  {
    .param [1]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.FreeWithAttribute::.ctor(string) = (01 00 0B 46 72 65 65 42 6F 6F 6C 65 61 6E 00 00)
  }
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Foundation.BOOL
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .field public int32 Value
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Test.Gdi.HGDIOBJ
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public void* Value
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Test.Gdi.HRGN
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.AlsoUsableForAttribute::.ctor(string) = (01 00 07 48 47 44 49 4F 42 4A 00 00)
  .field public void* Value
}

.class public sequential ansi sealed beforefieldinit Windows.Win32.Test.Gdi.INCOMPATIBLE_HRGN
       extends [netstandard]System.ValueType
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypedefAttribute::.ctor() = (01 00 00 00)
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.InvalidHandleValueAttribute::.ctor(int64) = (01 00 00 00 00 00 00 00 00 00 00 00)
  .field public void* Value
}

.class public abstract auto autochar sealed beforefieldinit Windows.Win32.Test.Gdi.Apis
       extends [netstandard]System.Object
{
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Foundation.BOOL DeleteObject(valuetype Windows.Win32.Test.Gdi.HGDIOBJ resource) cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.Gdi.HRGN CreateRectRgn() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0C 44 65 6C 65 74 65 4F 62 6A 65 63 74 00 00)
  }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.Gdi.HRGN CreateBorrowedRegion() cil managed { }
  .method public hidebysig static pinvokeimpl("fixture.dll" nomangle winapi)
          valuetype Windows.Win32.Test.Gdi.INCOMPATIBLE_HRGN CreateIncompatibleRegion() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.RAIIFreeAttribute::.ctor(string) = (01 00 0C 44 65 6C 65 74 65 4F 62 6A 65 63 74 00 00)
  }
}
