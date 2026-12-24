using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Simple_QR_Code_Maker.Helpers;

/// <summary>
/// A late-bound COM <c>IDispatch</c> wrapper that is safe under Native AOT. It uses only source-generated
/// P/Invokes and unmanaged function pointers over the COM vtable, so it does not depend on the built-in
/// COM interop (<c>Type.GetTypeFromProgID</c>, <c>InvokeMember</c>, <c>dynamic</c>, RCWs) that Native AOT removes.
/// </summary>
/// <remarks>
/// An instance holds one reference to the underlying interface pointer. It must be used and disposed on the
/// thread (apartment) that created it: releasing an STA object from another thread, for example a finalizer
/// thread, is not valid, so there is deliberately no finalizer.
/// Supported argument types: null, string, bool, int, double, <see cref="DispatchObject"/> and <see cref="Missing"/>.
/// </remarks>
internal sealed unsafe partial class DispatchObject : IDisposable
{
    /// <summary>Marshalled as VT_ERROR / DISP_E_PARAMNOTFOUND, for omitted optional parameters.</summary>
    internal static readonly object Missing = System.Reflection.Missing.Value;

    private const uint CLSCTX_SERVER = 0x15; // INPROC_SERVER | LOCAL_SERVER | REMOTE_SERVER
    private const uint COINIT_APARTMENTTHREADED = 0x2;
    private const uint LOCALE_USER_DEFAULT = 0x0400;
    private const int DISPID_PROPERTYPUT = -3;

    private const ushort DISPATCH_METHOD = 1;
    private const ushort DISPATCH_PROPERTYGET = 2;
    private const ushort DISPATCH_PROPERTYPUT = 4;
    private const ushort DISPATCH_PROPERTYPUTREF = 8;

    private const int DISP_E_EXCEPTION = unchecked((int)0x80020009);
    private const int DISP_E_PARAMNOTFOUND = unchecked((int)0x80020004);

    internal const ushort VT_EMPTY = 0;
    internal const ushort VT_NULL = 1;
    internal const ushort VT_I2 = 2;
    internal const ushort VT_I4 = 3;
    internal const ushort VT_R4 = 4;
    internal const ushort VT_R8 = 5;
    internal const ushort VT_CY = 6;
    internal const ushort VT_DATE = 7;
    internal const ushort VT_BSTR = 8;
    internal const ushort VT_DISPATCH = 9;
    internal const ushort VT_ERROR = 10;
    internal const ushort VT_BOOL = 11;
    internal const ushort VT_VARIANT = 12;
    internal const ushort VT_UNKNOWN = 13;
    internal const ushort VT_DECIMAL = 14;
    internal const ushort VT_I1 = 16;
    internal const ushort VT_UI1 = 17;
    internal const ushort VT_UI2 = 18;
    internal const ushort VT_UI4 = 19;
    internal const ushort VT_I8 = 20;
    internal const ushort VT_UI8 = 21;
    internal const ushort VT_INT = 22;
    internal const ushort VT_UINT = 23;
    internal const ushort VT_ARRAY = 0x2000;

    private static readonly Guid IID_IDispatch = new("00020400-0000-0000-C000-000000000046");

    private nint _ptr;

    private DispatchObject(nint ptr)
    {
        _ptr = ptr;
    }

    /// <summary>VARIANT as laid out on 64-bit Windows (24 bytes: vt, three reserved words, 16-byte union at offset 8).</summary>
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct NativeVariant
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public long llVal;
        [FieldOffset(8)] public double dblVal;
        [FieldOffset(8)] public nint ptrVal;
        [FieldOffset(8)] public int lVal;
        [FieldOffset(8)] public short iVal;
        [FieldOffset(8)] public float fltVal;
        [FieldOffset(8)] public byte bVal;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DispParams
    {
        public NativeVariant* rgvarg;
        public int* rgdispidNamedArgs;
        public uint cArgs;
        public uint cNamedArgs;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ExcepInfo
    {
        public ushort wCode;
        public ushort wReserved;
        public nint bstrSource;
        public nint bstrDescription;
        public nint bstrHelpFile;
        public uint dwHelpContext;
        public nint pvReserved;
        public nint pfnDeferredFillIn;
        public int scode;
    }

    [LibraryImport("ole32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CLSIDFromProgID(string progId, out Guid clsid);

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid rclsid, nint pUnkOuter, uint dwClsContext, in Guid riid, out nint ppv);

    [LibraryImport("ole32.dll")]
    private static partial int CoInitializeEx(nint pvReserved, uint dwCoInit);

    [LibraryImport("ole32.dll")]
    private static partial void CoUninitialize();

    [LibraryImport("oleaut32.dll")]
    private static partial int VariantClear(NativeVariant* pvarg);

    [LibraryImport("oleaut32.dll")]
    private static partial int VariantChangeType(NativeVariant* pvargDest, NativeVariant* pvarSrc, ushort wFlags, ushort vt);

    [LibraryImport("oleaut32.dll")]
    private static partial uint SafeArrayGetDim(nint psa);

    [LibraryImport("oleaut32.dll")]
    private static partial int SafeArrayGetLBound(nint psa, uint nDim, out int plLbound);

    [LibraryImport("oleaut32.dll")]
    private static partial int SafeArrayGetUBound(nint psa, uint nDim, out int plUbound);

    [LibraryImport("oleaut32.dll")]
    private static partial int SafeArrayGetElement(nint psa, int* rgIndices, NativeVariant* pv);

    /// <summary>
    /// Calls <c>CoInitializeEx(COINIT_APARTMENTTHREADED)</c> on the current thread.
    /// Call <see cref="CoUninitializeApartment"/> when the result is S_OK (0) or S_FALSE (1).
    /// </summary>
    internal static int CoInitializeApartmentThreaded() => CoInitializeEx(0, COINIT_APARTMENTTHREADED);

    internal static void CoUninitializeApartment() => CoUninitialize();

    /// <summary>True when the ProgID resolves to a CLSID (<c>CLSIDFromProgID</c> succeeds).</summary>
    internal static bool IsProgIdRegistered(string progId)
    {
        if (string.IsNullOrEmpty(progId))
            return false;

        return CLSIDFromProgID(progId, out _) >= 0;
    }

    /// <summary>Creates the registered COM server for the ProgID and returns its <c>IDispatch</c>.</summary>
    /// <exception cref="COMException">The ProgID is not registered or the server could not be created.</exception>
    internal static DispatchObject CreateFromProgId(string progId)
    {
        Debug.Assert(sizeof(NativeVariant) == 24 && sizeof(nint) == 8, "VARIANT layout assumes 64-bit Windows.");
        ArgumentException.ThrowIfNullOrEmpty(progId);

        int hr = CLSIDFromProgID(progId, out Guid clsid);
        if (hr < 0)
            throw new COMException($"The ProgID '{progId}' is not registered.", hr);

        hr = CoCreateInstance(in clsid, 0, CLSCTX_SERVER, in IID_IDispatch, out nint dispatch);
        if (hr < 0)
            throw new COMException($"Unable to create an instance of '{progId}'.", hr);

        return new DispatchObject(dispatch);
    }

    /// <summary>Gets a property, passing <paramref name="indexes"/> for indexed properties such as <c>Cells.Item(row, col)</c>.</summary>
    internal object? GetProperty(string name, params object?[] indexes)
        => InvokeCore(name, DISPATCH_PROPERTYGET, indexes, isPropertyPut: false, putValue: null);

    /// <summary>
    /// Sets a property, passing <paramref name="indexes"/> for indexed properties. Storing an object
    /// (<see cref="DispatchObject"/>) uses DISPATCH_PROPERTYPUTREF, which is what COM expects for object assignment.
    /// </summary>
    internal void SetProperty(string name, object? value, params object?[] indexes)
        => InvokeCore(name, value is DispatchObject ? DISPATCH_PROPERTYPUTREF : DISPATCH_PROPERTYPUT, indexes, isPropertyPut: true, putValue: value);

    /// <summary>Invokes a method.</summary>
    internal object? Invoke(string name, params object?[] args)
        => InvokeCore(name, DISPATCH_METHOD, args, isPropertyPut: false, putValue: null);

    public void Dispose()
    {
        nint ptr = _ptr;
        if (ptr == 0)
            return;

        _ptr = 0;
        Release(ptr);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_ptr == 0, this);

    private static nint* VtableOf(nint comPtr) => *(nint**)comPtr;

    private static int QueryInterface(nint comPtr, in Guid iid, out nint result)
    {
        nint output = 0;
        int hr;
        fixed (Guid* pIid = &iid)
        {
            hr = ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)VtableOf(comPtr)[0])(comPtr, pIid, &output);
        }

        result = output;
        return hr;
    }

    private static void AddRef(nint comPtr)
        => ((delegate* unmanaged[Stdcall]<nint, uint>)VtableOf(comPtr)[1])(comPtr);

    private static void Release(nint comPtr)
        => ((delegate* unmanaged[Stdcall]<nint, uint>)VtableOf(comPtr)[2])(comPtr);

    private int GetDispId(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        Guid iidNull = default;
        int dispId = 0;
        int hr;

        fixed (char* pName = name)
        {
            char* names = pName;
            hr = ((delegate* unmanaged[Stdcall]<nint, Guid*, char**, uint, uint, int*, int>)VtableOf(_ptr)[5])(
                _ptr, &iidNull, &names, 1, LOCALE_USER_DEFAULT, &dispId);
        }

        if (hr < 0)
            throw new COMException($"The member '{name}' was not found on the COM object (HRESULT 0x{hr:X8}).", hr);

        return dispId;
    }

    private object? InvokeCore(string name, ushort flags, object?[] args, bool isPropertyPut, object? putValue)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(args);

        int dispId = GetDispId(name);

        // rgvarg holds the arguments in reverse order. For a property put the new value is at index 0,
        // followed by the indexes in reverse order, and it is the single named argument (DISPID_PROPERTYPUT).
        int argCount = args.Length + (isPropertyPut ? 1 : 0);
        NativeVariant[] variants = new NativeVariant[argCount];
        int converted = 0;
        NativeVariant result = default;
        ExcepInfo excep = default;
        int hr;

        try
        {
            if (isPropertyPut)
            {
                ToVariant(putValue, out variants[0]);
                converted++;
            }

            for (int i = 0; i < args.Length; i++)
            {
                ToVariant(args[args.Length - 1 - i], out variants[converted]);
                converted++;
            }

            int namedDispId = DISPID_PROPERTYPUT;
            Guid iidNull = default;
            uint argErr = 0;

            fixed (NativeVariant* pArgs = variants)
            {
                DispParams dispParams = new()
                {
                    rgvarg = pArgs,
                    rgdispidNamedArgs = isPropertyPut ? &namedDispId : null,
                    cArgs = (uint)argCount,
                    cNamedArgs = isPropertyPut ? 1u : 0u,
                };

                hr = ((delegate* unmanaged[Stdcall]<nint, int, Guid*, uint, ushort, DispParams*, NativeVariant*, ExcepInfo*, uint*, int>)VtableOf(_ptr)[6])(
                    _ptr, dispId, &iidNull, LOCALE_USER_DEFAULT, flags, &dispParams,
                    isPropertyPut ? null : &result, &excep, &argErr);
            }
        }
        finally
        {
            for (int i = 0; i < converted; i++)
            {
                fixed (NativeVariant* p = &variants[i])
                    VariantClear(p);
            }
        }

        if (hr < 0)
        {
            VariantClear(&result);
            throw CreateInvokeException(name, hr, ref excep);
        }

        return isPropertyPut ? null : VariantToObject(ref result);
    }

    private static COMException CreateInvokeException(string name, int hr, ref ExcepInfo excep)
    {
        if (hr != DISP_E_EXCEPTION)
            return new COMException($"Invoking '{name}' on the COM object failed (HRESULT 0x{hr:X8}).", hr);

        if (excep.pfnDeferredFillIn != 0)
        {
            fixed (ExcepInfo* pExcep = &excep)
            {
                _ = ((delegate* unmanaged[Stdcall]<ExcepInfo*, int>)excep.pfnDeferredFillIn)(pExcep);
            }
        }

        string? description = excep.bstrDescription != 0 ? Marshal.PtrToStringBSTR(excep.bstrDescription) : null;

        if (excep.bstrSource != 0)
            Marshal.FreeBSTR(excep.bstrSource);
        if (excep.bstrDescription != 0)
            Marshal.FreeBSTR(excep.bstrDescription);
        if (excep.bstrHelpFile != 0)
            Marshal.FreeBSTR(excep.bstrHelpFile);

        excep.bstrSource = 0;
        excep.bstrDescription = 0;
        excep.bstrHelpFile = 0;

        int code = excep.scode != 0 ? excep.scode : hr;
        string message = string.IsNullOrWhiteSpace(description)
            ? $"The COM object reported an error while invoking '{name}' (HRESULT 0x{code:X8})."
            : description;

        return new COMException(message, code);
    }

    private static void ToVariant(object? value, out NativeVariant variant)
    {
        variant = default;

        switch (value)
        {
            case null:
                break;
            case string text:
                variant.vt = VT_BSTR;
                variant.ptrVal = Marshal.StringToBSTR(text);
                break;
            case bool flag:
                variant.vt = VT_BOOL;
                variant.iVal = flag ? (short)-1 : (short)0;
                break;
            case int number:
                variant.vt = VT_I4;
                variant.lVal = number;
                break;
            case double number:
                variant.vt = VT_R8;
                variant.dblVal = number;
                break;
            case DispatchObject dispatch:
                dispatch.ThrowIfDisposed();
                AddRef(dispatch._ptr);
                variant.vt = VT_DISPATCH;
                variant.ptrVal = dispatch._ptr;
                break;
            case System.Reflection.Missing:
                variant.vt = VT_ERROR;
                variant.lVal = DISP_E_PARAMNOTFOUND;
                break;
            default:
                throw new ArgumentException(
                    $"Arguments of type '{value.GetType().Name}' are not supported for COM dispatch calls.",
                    nameof(value));
        }
    }

    /// <summary>
    /// Converts a VARIANT to a managed value and clears it. A VT_DISPATCH result transfers its reference to the
    /// returned <see cref="DispatchObject"/> instead of being cleared.
    /// </summary>
    internal static object? VariantToObject(ref NativeVariant variant)
    {
        if (variant.vt == VT_DISPATCH)
        {
            nint dispatch = variant.ptrVal;
            variant = default;
            return dispatch == 0 ? null : new DispatchObject(dispatch);
        }

        try
        {
            return ConvertVariant(ref variant);
        }
        finally
        {
            fixed (NativeVariant* p = &variant)
                VariantClear(p);
        }
    }

    private static object? ConvertVariant(ref NativeVariant variant)
    {
        ushort vt = variant.vt;

        if ((vt & VT_ARRAY) != 0)
        {
            if (vt != (VT_ARRAY | VT_VARIANT))
                throw new NotSupportedException($"SAFEARRAY element type 0x{vt & ~VT_ARRAY:X} is not supported; only VT_VARIANT arrays are.");

            return SafeArrayToObject(variant.ptrVal);
        }

        switch (vt)
        {
            case VT_EMPTY:
            case VT_NULL:
                return null;
            case VT_BSTR:
                return variant.ptrVal == 0 ? string.Empty : Marshal.PtrToStringBSTR(variant.ptrVal);
            case VT_I1:
                return (int)(sbyte)variant.bVal;
            case VT_UI1:
                return (int)variant.bVal;
            case VT_I2:
                return (int)variant.iVal;
            case VT_UI2:
                return (int)(ushort)variant.iVal;
            case VT_I4:
            case VT_INT:
                return variant.lVal;
            case VT_UI4:
            case VT_UINT:
                {
                    uint unsignedValue = (uint)variant.lVal;
                    if (unsignedValue <= int.MaxValue)
                        return (int)unsignedValue;

                    return (long)unsignedValue;
                }
            case VT_I8:
                return variant.llVal;
            case VT_R4:
                return (double)variant.fltVal;
            case VT_R8:
                return variant.dblVal;
            case VT_BOOL:
                return variant.iVal != 0;
            case VT_DATE:
                return DateTime.FromOADate(variant.dblVal);
            case VT_ERROR:
                return variant.lVal;
            case VT_UNKNOWN:
                {
                    if (variant.ptrVal == 0)
                        return null;

                    int hr = QueryInterface(variant.ptrVal, in IID_IDispatch, out nint dispatch);
                    if (hr < 0)
                        throw new COMException("The returned object does not support IDispatch.", hr);

                    return new DispatchObject(dispatch);
                }
            default:
                return ConvertViaString(ref variant);
        }
    }

    private static string? ConvertViaString(ref NativeVariant variant)
    {
        NativeVariant text = default;

        fixed (NativeVariant* pSource = &variant)
        {
            int hr = VariantChangeType(&text, pSource, 0, VT_BSTR);
            if (hr < 0)
                throw new COMException($"Unable to convert a VARIANT of type 0x{variant.vt:X} to text.", hr);
        }

        try
        {
            return text.ptrVal == 0 ? string.Empty : Marshal.PtrToStringBSTR(text.ptrVal);
        }
        finally
        {
            VariantClear(&text);
        }
    }

    private static object? SafeArrayToObject(nint psa)
    {
        if (psa == 0)
            return null;

        uint dimensions = SafeArrayGetDim(psa);
        if (dimensions is not (1 or 2))
            throw new NotSupportedException($"SAFEARRAYs with {dimensions} dimensions are not supported.");

        GetBounds(psa, 1, out int lower0, out int length0);

        if (dimensions == 1)
        {
            object?[] values = new object?[length0];
            int* index = stackalloc int[1];

            for (int i = 0; i < length0; i++)
            {
                index[0] = lower0 + i;
                values[i] = GetElement(psa, index);
            }

            return values;
        }

        GetBounds(psa, 2, out int lower1, out int length1);
        object?[,] matrix = new object?[length0, length1];
        int* indexes = stackalloc int[2];

        for (int i = 0; i < length0; i++)
        {
            for (int j = 0; j < length1; j++)
            {
                indexes[0] = lower0 + i;
                indexes[1] = lower1 + j;
                matrix[i, j] = GetElement(psa, indexes);
            }
        }

        return matrix;
    }

    private static void GetBounds(nint psa, uint dimension, out int lower, out int length)
    {
        int hr = SafeArrayGetLBound(psa, dimension, out lower);
        if (hr < 0)
            throw new COMException("Unable to read the SAFEARRAY lower bound.", hr);

        hr = SafeArrayGetUBound(psa, dimension, out int upper);
        if (hr < 0)
            throw new COMException("Unable to read the SAFEARRAY upper bound.", hr);

        length = Math.Max(0, upper - lower + 1);
    }

    private static object? GetElement(nint psa, int* indexes)
    {
        NativeVariant element = default;
        int hr = SafeArrayGetElement(psa, indexes, &element);
        if (hr < 0)
            throw new COMException("Unable to read a SAFEARRAY element.", hr);

        return VariantToObject(ref element);
    }
}
