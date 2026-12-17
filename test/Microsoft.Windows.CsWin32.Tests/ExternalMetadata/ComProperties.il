// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
//
// Optional sequence-zero return rows must not affect COM property projection.
// Assemble with: ilasm /dll /output=ComProperties.winmd ComProperties.il

.assembly extern netstandard { .publickeytoken = (CC 7B 13 FF CD 2D DD 51) .ver 2:1:0:0 }
.assembly extern Windows.Win32.winmd { .ver 0:0:0:0 }
.assembly ComProperties { .ver 1:0:0:0 }
.module ComProperties.winmd
.corflags 0x00000001

.class interface public abstract auto ansi ComProperties.IOptionalReturnRow
       implements [Windows.Win32.winmd]Windows.Win32.System.Com.IUnknown
{
  .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.GuidAttribute::.ctor(uint32, uint16, uint16, uint8, uint8, uint8, uint8, uint8, uint8, uint8, uint8) = (01 00 01 00 00 00 00 00 00 00 C0 00 00 00 00 00 00 46 00 00)

  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT get_WithReturnRow([out] int32* pValue) cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypeNameAttribute::.ctor(string) = (01 00 07 48 52 45 53 55 4C 54 00 00)
  }
  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT put_WithReturnRow([in] int32 pValue) cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypeNameAttribute::.ctor(string) = (01 00 07 48 52 45 53 55 4C 54 00 00)
  }
  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT get_WithoutReturnRow([out] int32* pValue) cil managed { }
  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT put_WithoutReturnRow([in] int32 pValue) cil managed { }

  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT set_SetWithReturnRow([in] int32 pValue) cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypeNameAttribute::.ctor(string) = (01 00 07 48 52 45 53 55 4C 54 00 00)
  }
  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT set_SetWithoutReturnRow([in] int32 pValue) cil managed { }

  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT get_NotOutWithReturnRow([in] int32* pValue) cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypeNameAttribute::.ctor(string) = (01 00 07 48 52 45 53 55 4C 54 00 00)
  }
  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT get_NotOutWithoutReturnRow([in] int32* pValue) cil managed { }
  .method public hidebysig specialname newslot abstract virtual instance
          int32 get_NotHresultWithReturnRow([out] int32* pValue) cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypeNameAttribute::.ctor(string) = (01 00 07 48 52 45 53 55 4C 54 00 00)
  }
  .method public hidebysig specialname newslot abstract virtual instance
          int32 get_NotHresultWithoutReturnRow([out] int32* pValue) cil managed { }
  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT get_PreservedWithReturnRow([out] int32* pValue) cil managed preservesig
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypeNameAttribute::.ctor(string) = (01 00 07 48 52 45 53 55 4C 54 00 00)
  }
  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT get_PreservedWithoutReturnRow([out] int32* pValue) cil managed preservesig { }
  .method public hidebysig newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT get_NotSpecialNameWithReturnRow([out] int32* pValue) cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypeNameAttribute::.ctor(string) = (01 00 07 48 52 45 53 55 4C 54 00 00)
  }
  .method public hidebysig newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT get_NotSpecialNameWithoutReturnRow([out] int32* pValue) cil managed { }
  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT get_IndexedWithReturnRow([in] int32 index, [out] int32* pValue) cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypeNameAttribute::.ctor(string) = (01 00 07 48 52 45 53 55 4C 54 00 00)
  }
  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT get_IndexedWithoutReturnRow([in] int32 index, [out] int32* pValue) cil managed { }
  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT get_ZeroWithReturnRow() cil managed
  {
    .param [0]
    .custom instance void [Windows.Win32.winmd]Windows.Win32.Foundation.Metadata.NativeTypeNameAttribute::.ctor(string) = (01 00 07 48 52 45 53 55 4C 54 00 00)
  }
  .method public hidebysig specialname newslot abstract virtual instance
          valuetype [Windows.Win32.winmd]Windows.Win32.Foundation.HRESULT get_ZeroWithoutReturnRow() cil managed { }
}
