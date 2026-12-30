#if usesComSourceGenerators
[global::System.Runtime.InteropServices.Marshalling.CustomMarshaller(
	typeof(object),
	global::System.Runtime.InteropServices.Marshalling.MarshalMode.ManagedToUnmanagedOut,
	typeof(ComOrWinRTObjectMarshaller))]
[global::System.Runtime.InteropServices.Marshalling.CustomMarshaller(
	typeof(object),
	global::System.Runtime.InteropServices.Marshalling.MarshalMode.UnmanagedToManagedOut,
	typeof(ComOrWinRTObjectMarshaller))]
#endif
internal static unsafe class ComOrWinRTObjectMarshaller
{
	private const int E_NOINTERFACE = unchecked((int)0x80004002);

	private static readonly global::System.Guid IID_IUnknown = new global::System.Guid(0x00000000, 0x0000, 0x0000, 0xC0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46);
	private static readonly global::System.Guid IID_IInspectable = new global::System.Guid(0xAF86E2E0, 0xB12D, 0x4C6A, 0x9C, 0x5A, 0xD7, 0xAA, 0x65, 0x10, 0x1E, 0x90);

	/// <summary>Gets the interface identifier to request for a friendly generic COM output.</summary>
	internal static global::System.Guid GetIID<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields)] T>()
		where T : class
	{
		global::System.Type type = typeof(T);
		if (type == typeof(object))
		{
			return IID_IUnknown;
		}

		if (!global::WinRT.Projections.IsTypeWindowsRuntimeType(type))
		{
			return type.GUID;
		}

		if (type.IsClass)
		{
			var projection = global::System.Reflection.CustomAttributeExtensions
				.GetCustomAttribute<global::WinRT.ProjectedRuntimeClassAttribute>(type);
			if (projection is not null)
			{
				return GetRuntimeClassIID(projection);
			}
		}

		return global::WinRT.GuidGenerator.CreateIID(type);
	}

	/// <summary>Gets a runtime class's default interface IID using modern C#/WinRT projection metadata.</summary>
	[global::System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(
		"Trimming",
		"IL2072",
		Justification = "Type-based C#/WinRT projections supply trim-safe GUID metadata. CreateIID requires public fields only for legacy projections, which this method rejects.")]
	private static global::System.Guid GetRuntimeClassIID(global::WinRT.ProjectedRuntimeClassAttribute projection)
	{
		global::System.Type defaultInterface = projection.DefaultInterface
			?? throw new global::System.NotSupportedException(
				"Runtime-class outputs require a C#/WinRT projection that identifies its default interface by type.");
		return global::WinRT.GuidGenerator.CreateIID(defaultInterface);
	}

#if usesComSourceGenerators
	/// <summary>Projects a native COM identity as a Windows Runtime object when it implements <c>IInspectable</c>.</summary>
	public static object ConvertToManaged(nint value)
	{
		if (value == 0)
		{
			return null;
		}

		global::System.Guid iid = IID_IInspectable;
		int hr = global::System.Runtime.InteropServices.Marshal.QueryInterface(value, in iid, out nint inspectable);
		if (hr >= 0)
		{
			try
			{
				return global::WinRT.MarshalInspectable<object>.FromAbi(inspectable);
			}
			finally
			{
				global::System.Runtime.InteropServices.Marshal.Release(inspectable);
			}
		}

		if (hr != E_NOINTERFACE)
		{
			global::System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
		}

		return global::System.Runtime.InteropServices.Marshalling.ComInterfaceMarshaller<object>.ConvertToManaged((void*)value);
	}

	/// <summary>Preserves existing RCWs, uses COM marshalling for generated COM classes, and uses C#/WinRT otherwise.</summary>
	public static nint ConvertToUnmanaged(object value)
	{
		if (value is null)
		{
			return 0;
		}

		if (global::System.Runtime.InteropServices.ComWrappers.TryGetComInstance(value, out nint comInstance))
		{
			return comInstance;
		}

		if (global::System.Runtime.InteropServices.Marshal.IsComObject(value))
		{
			return global::System.Runtime.InteropServices.Marshal.GetIUnknownForObject(value);
		}

		if (value.GetType().IsDefined(
			typeof(global::System.Runtime.InteropServices.Marshalling.GeneratedComClassAttribute),
			inherit: false))
		{
			return (nint)global::System.Runtime.InteropServices.Marshalling.ComInterfaceMarshaller<object>
				.ConvertToUnmanaged(value);
		}

		return global::WinRT.MarshalInspectable<object>.FromManaged(value);
	}

	/// <summary>Releases the ABI identity pointer produced for or received from source-generated interop.</summary>
	public static void Free(nint value) =>
		global::System.Runtime.InteropServices.Marshalling.ComInterfaceMarshaller<object>.Free((void*)value);
#else
	/// <summary>Uses built-in COM for imported interfaces and adaptive projection for other outputs.</summary>
	internal static T ConvertToManaged<T>(nint value)
		where T : class
	{
		if (typeof(T).IsImport)
		{
			return value == 0 ? null : (T)global::System.Runtime.InteropServices.Marshal.GetObjectForIUnknown(value);
		}

		return (T)ConvertToManaged(value);
	}

	/// <summary>Preserves built-in COM wrappers requested through imported interfaces.</summary>
	internal static T ConvertToManaged<T>(object value)
		where T : class
	{
		return typeof(T).IsImport ? (T)value : (T)ConvertToManaged(value);
	}

	/// <summary>Projects a native COM identity as a Windows Runtime object when it implements <c>IInspectable</c>.</summary>
	internal static object ConvertToManaged(nint value)
	{
		if (value == 0)
		{
			return null;
		}

		global::System.Guid iid = IID_IInspectable;
		int hr = global::System.Runtime.InteropServices.Marshal.QueryInterface(value, in iid, out nint inspectable);
		if (hr >= 0)
		{
			try
			{
				return global::WinRT.MarshalInspectable<object>.FromAbi(inspectable);
			}
			finally
			{
				global::System.Runtime.InteropServices.Marshal.Release(inspectable);
			}
		}

		if (hr != E_NOINTERFACE)
		{
			global::System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
		}

		return global::System.Runtime.InteropServices.Marshal.GetObjectForIUnknown(value);
	}

	/// <summary>
	/// Reprojects a built-in COM wrapper through C#/WinRT when the native identity implements <c>IInspectable</c>.
	/// </summary>
	internal static object ConvertToManaged(object value)
	{
		if (value is null)
		{
			return null;
		}

		nint identity = global::System.Runtime.InteropServices.Marshal.GetIUnknownForObject(value);
		try
		{
			global::System.Guid iid = IID_IInspectable;
			int hr = global::System.Runtime.InteropServices.Marshal.QueryInterface(identity, in iid, out nint inspectable);
			if (hr >= 0)
			{
				try
				{
					return global::WinRT.MarshalInspectable<object>.FromAbi(inspectable);
				}
				finally
				{
					global::System.Runtime.InteropServices.Marshal.Release(inspectable);
				}
			}

			if (hr != E_NOINTERFACE)
			{
				global::System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
			}

			return value;
		}
		finally
		{
			global::System.Runtime.InteropServices.Marshal.Release(identity);
		}
	}

	/// <summary>Preserves existing COM wrappers and otherwise creates a built-in COM callable wrapper.</summary>
	internal static nint ConvertToUnmanaged(object value)
	{
		if (value is null)
		{
			return 0;
		}

		if (global::System.Runtime.InteropServices.ComWrappers.TryGetComInstance(value, out nint comInstance))
		{
			return comInstance;
		}

		return global::System.Runtime.InteropServices.Marshal.GetIUnknownForObject(value);
	}

	/// <summary>Releases an ABI identity pointer produced for or received from built-in COM interop.</summary>
	internal static void Free(nint value)
	{
		if (value != 0)
		{
			global::System.Runtime.InteropServices.Marshal.Release(value);
		}
	}
#endif
}
