using Simple_QR_Code_Maker.Helpers;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using NativeVariant = Simple_QR_Code_Maker.Helpers.DispatchObject.NativeVariant;

namespace Simple_QR_Code_Maker.Windows.Tests.Helpers;

/// <summary>
/// Exercises the AOT-safe IDispatch wrapper against the scripting objects that ship with Windows (scrrun.dll),
/// so no Excel installation is needed.
/// </summary>
[TestClass]
public sealed unsafe partial class DispatchObjectTests
{
    private const int DISP_E_EXCEPTION = unchecked((int)0x80020009);
    private const int DISP_E_PARAMNOTFOUND = unchecked((int)0x80020004);

    [StructLayout(LayoutKind.Sequential)]
    private struct SafeArrayBound
    {
        public uint cElements;
        public int lLbound;
    }

    [LibraryImport("oleaut32.dll")]
    private static partial nint SafeArrayCreate(ushort vt, uint cDims, SafeArrayBound* rgsabound);

    [LibraryImport("oleaut32.dll")]
    private static partial int SafeArrayPutElement(nint psa, int* rgIndices, void* pv);

    [TestMethod]
    public void VariantIs24BytesOn64BitWindows()
    {
        Assert.AreEqual(8, sizeof(nint));
        Assert.AreEqual(24, sizeof(NativeVariant));
    }

    [TestMethod]
    public void IsProgIdRegisteredReflectsRegistration()
    {
        Assert.IsTrue(DispatchObject.IsProgIdRegistered("Scripting.Dictionary"));
        Assert.IsFalse(DispatchObject.IsProgIdRegistered("Simple.QrCodeMaker.DoesNotExist"));
        Assert.IsFalse(DispatchObject.IsProgIdRegistered(""));
    }

    [TestMethod]
    public void CreateFromUnregisteredProgIdThrowsComException()
    {
        RunSta(() =>
        {
            COMException ex = Assert.ThrowsExactly<COMException>(
                () => DispatchObject.CreateFromProgId("Simple.QrCodeMaker.DoesNotExist"));
            Assert.AreNotEqual(0, ex.HResult);
        });
    }

    [TestMethod]
    public void DictionaryRoundTripsStringIntBoolDoubleAndNullValues()
    {
        RunSta(() =>
        {
            using DispatchObject dictionary = DispatchObject.CreateFromProgId("Scripting.Dictionary");

            Assert.AreEqual(0, dictionary.GetProperty("Count"));

            dictionary.Invoke("Add", "text", "value");
            dictionary.Invoke("Add", "number", 42);
            dictionary.Invoke("Add", "flag", true);
            dictionary.Invoke("Add", "real", 1.5);
            dictionary.Invoke("Add", "nothing", null);

            Assert.AreEqual(5, dictionary.GetProperty("Count"));
            Assert.AreEqual("value", dictionary.GetProperty("Item", "text"));
            Assert.AreEqual(42, dictionary.GetProperty("Item", "number"));
            Assert.AreEqual(true, dictionary.GetProperty("Item", "flag"));
            Assert.AreEqual(1.5, dictionary.GetProperty("Item", "real"));
            Assert.IsNull(dictionary.GetProperty("Item", "nothing"));
        });
    }

    [TestMethod]
    public void IndexedSetPropertyReplacesValueByKey()
    {
        RunSta(() =>
        {
            using DispatchObject dictionary = DispatchObject.CreateFromProgId("Scripting.Dictionary");
            dictionary.Invoke("Add", "key", "before");

            dictionary.SetProperty("Item", "after", "key");

            Assert.AreEqual("after", dictionary.GetProperty("Item", "key"));
            Assert.AreEqual(1, dictionary.GetProperty("Count"));
        });
    }

    [TestMethod]
    public void ExistsReturnsBool()
    {
        RunSta(() =>
        {
            using DispatchObject dictionary = DispatchObject.CreateFromProgId("Scripting.Dictionary");
            dictionary.Invoke("Add", "present", 1);

            Assert.AreEqual(true, dictionary.Invoke("Exists", "present"));
            Assert.AreEqual(false, dictionary.Invoke("Exists", "absent"));
        });
    }

    [TestMethod]
    public void SetPropertyThenGetPropertyOnEmptyDictionary()
    {
        RunSta(() =>
        {
            using DispatchObject dictionary = DispatchObject.CreateFromProgId("Scripting.Dictionary");

            dictionary.SetProperty("CompareMode", 1);

            Assert.AreEqual(1, dictionary.GetProperty("CompareMode"));
        });
    }

    [TestMethod]
    public void KeysReturnsZeroBasedOneDimensionalArray()
    {
        RunSta(() =>
        {
            using DispatchObject dictionary = DispatchObject.CreateFromProgId("Scripting.Dictionary");
            dictionary.Invoke("Add", "first", 1);
            dictionary.Invoke("Add", "second", 2);

            object?[]? keys = dictionary.Invoke("Keys") as object?[];

            Assert.IsNotNull(keys);
            CollectionAssert.AreEqual(new object?[] { "first", "second" }, keys);
        });
    }

    [TestMethod]
    public void KeysOfEmptyDictionaryIsEmptyArray()
    {
        RunSta(() =>
        {
            using DispatchObject dictionary = DispatchObject.CreateFromProgId("Scripting.Dictionary");

            object?[]? keys = dictionary.Invoke("Keys") as object?[];

            Assert.IsNotNull(keys);
            Assert.AreEqual(0, keys.Length);
        });
    }

    [TestMethod]
    public void DispatchObjectArgumentsAndResultsRoundTrip()
    {
        RunSta(() =>
        {
            using DispatchObject outer = DispatchObject.CreateFromProgId("Scripting.Dictionary");
            using DispatchObject inner = DispatchObject.CreateFromProgId("Scripting.Dictionary");
            inner.Invoke("Add", "x", 7);

            outer.SetProperty("Item", inner, "child");

            using DispatchObject? fetched = outer.GetProperty("Item", "child") as DispatchObject;
            Assert.IsNotNull(fetched);
            Assert.AreEqual(1, fetched.GetProperty("Count"));
            Assert.AreEqual(7, fetched.GetProperty("Item", "x"));
        });
    }

    [TestMethod]
    public void DuplicateKeyThrowsComExceptionWithDescription()
    {
        RunSta(() =>
        {
            using DispatchObject dictionary = DispatchObject.CreateFromProgId("Scripting.Dictionary");
            dictionary.Invoke("Add", "dup", 1);

            COMException ex = Assert.ThrowsExactly<COMException>(() => dictionary.Invoke("Add", "dup", 2));

            Assert.IsFalse(string.IsNullOrWhiteSpace(ex.Message));
            Assert.AreNotEqual(0, ex.HResult);
            Assert.AreNotEqual(DISP_E_EXCEPTION, ex.HResult, "The exception scode should replace DISP_E_EXCEPTION.");
        });
    }

    [TestMethod]
    public void UnknownMemberThrowsComExceptionNamingTheMember()
    {
        RunSta(() =>
        {
            using DispatchObject dictionary = DispatchObject.CreateFromProgId("Scripting.Dictionary");

            COMException ex = Assert.ThrowsExactly<COMException>(() => dictionary.GetProperty("NoSuchMember"));

            StringAssert.Contains(ex.Message, "NoSuchMember");
        });
    }

    [TestMethod]
    public void UnsupportedArgumentTypeThrowsArgumentExceptionAndLeavesObjectUsable()
    {
        RunSta(() =>
        {
            using DispatchObject dictionary = DispatchObject.CreateFromProgId("Scripting.Dictionary");

            Assert.ThrowsExactly<ArgumentException>(() => dictionary.Invoke("Add", "key", new object()));

            Assert.AreEqual(0, dictionary.GetProperty("Count"));
        });
    }

    [TestMethod]
    public void TextStreamIsCreatedWithMissingArgumentsAndWritesFile()
    {
        string directory = Path.Combine(Path.GetTempPath(), "SimpleQrCodeMakerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        try
        {
            string path = Path.Combine(directory, "dispatch.txt");

            RunSta(() =>
            {
                using DispatchObject fileSystem = DispatchObject.CreateFromProgId("Scripting.FileSystemObject");

                using DispatchObject? stream = fileSystem.Invoke(
                    "CreateTextFile",
                    path,
                    DispatchObject.Missing,
                    DispatchObject.Missing) as DispatchObject;

                Assert.IsNotNull(stream);
                stream.Invoke("Write", "hello");
                stream.Invoke("Close");
            });

            Assert.AreEqual("hello", File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void UseAfterDisposeThrowsObjectDisposedException()
    {
        RunSta(() =>
        {
            DispatchObject dictionary = DispatchObject.CreateFromProgId("Scripting.Dictionary");
            dictionary.Dispose();
            dictionary.Dispose();

            Assert.ThrowsExactly<ObjectDisposedException>(() => dictionary.GetProperty("Count"));
            Assert.ThrowsExactly<ObjectDisposedException>(() => dictionary.SetProperty("CompareMode", 1));
            Assert.ThrowsExactly<ObjectDisposedException>(() => dictionary.Invoke("RemoveAll"));
        });
    }

    [TestMethod]
    public void DisposedDispatchObjectCannotBePassedAsArgument()
    {
        RunSta(() =>
        {
            using DispatchObject outer = DispatchObject.CreateFromProgId("Scripting.Dictionary");
            DispatchObject inner = DispatchObject.CreateFromProgId("Scripting.Dictionary");
            inner.Dispose();

            Assert.ThrowsExactly<ObjectDisposedException>(() => outer.Invoke("Add", "child", inner));
            Assert.AreEqual(0, outer.GetProperty("Count"));
        });
    }

    [TestMethod]
    public void VariantToObjectConvertsScalarTypes()
    {
        NativeVariant bstr = default;
        bstr.vt = DispatchObject.VT_BSTR;
        bstr.ptrVal = Marshal.StringToBSTR("text");
        Assert.AreEqual("text", DispatchObject.VariantToObject(ref bstr));

        NativeVariant nullBstr = default;
        nullBstr.vt = DispatchObject.VT_BSTR;
        Assert.AreEqual(string.Empty, DispatchObject.VariantToObject(ref nullBstr));

        NativeVariant real = default;
        real.vt = DispatchObject.VT_R8;
        real.dblVal = 42.25;
        Assert.AreEqual(42.25, DispatchObject.VariantToObject(ref real));

        NativeVariant single = default;
        single.vt = DispatchObject.VT_R4;
        single.fltVal = 0.5f;
        Assert.AreEqual(0.5, DispatchObject.VariantToObject(ref single));

        NativeVariant yes = default;
        yes.vt = DispatchObject.VT_BOOL;
        yes.iVal = -1;
        Assert.AreEqual(true, DispatchObject.VariantToObject(ref yes));

        NativeVariant no = default;
        no.vt = DispatchObject.VT_BOOL;
        Assert.AreEqual(false, DispatchObject.VariantToObject(ref no));

        NativeVariant error = default;
        error.vt = DispatchObject.VT_ERROR;
        error.lVal = DISP_E_PARAMNOTFOUND;
        Assert.AreEqual(DISP_E_PARAMNOTFOUND, DispatchObject.VariantToObject(ref error));

        NativeVariant date = default;
        date.vt = DispatchObject.VT_DATE;
        date.dblVal = 45000.5;
        Assert.AreEqual(DateTime.FromOADate(45000.5), DispatchObject.VariantToObject(ref date));

        NativeVariant empty = default;
        Assert.IsNull(DispatchObject.VariantToObject(ref empty));

        NativeVariant nullVariant = default;
        nullVariant.vt = DispatchObject.VT_NULL;
        Assert.IsNull(DispatchObject.VariantToObject(ref nullVariant));
    }

    [TestMethod]
    public void VariantToObjectConvertsIntegerTypes()
    {
        NativeVariant i2 = default;
        i2.vt = DispatchObject.VT_I2;
        i2.iVal = -5;
        Assert.AreEqual(-5, DispatchObject.VariantToObject(ref i2));

        NativeVariant ui2 = default;
        ui2.vt = DispatchObject.VT_UI2;
        ui2.iVal = unchecked((short)0xFFFF);
        Assert.AreEqual(65535, DispatchObject.VariantToObject(ref ui2));

        NativeVariant i1 = default;
        i1.vt = DispatchObject.VT_I1;
        i1.bVal = unchecked((byte)-3);
        Assert.AreEqual(-3, DispatchObject.VariantToObject(ref i1));

        NativeVariant ui1 = default;
        ui1.vt = DispatchObject.VT_UI1;
        ui1.bVal = 200;
        Assert.AreEqual(200, DispatchObject.VariantToObject(ref ui1));

        NativeVariant i4 = default;
        i4.vt = DispatchObject.VT_I4;
        i4.lVal = int.MinValue;
        Assert.AreEqual(int.MinValue, DispatchObject.VariantToObject(ref i4));

        NativeVariant smallUnsigned = default;
        smallUnsigned.vt = DispatchObject.VT_UI4;
        smallUnsigned.lVal = 7;
        Assert.AreEqual(7, DispatchObject.VariantToObject(ref smallUnsigned));

        NativeVariant largeUnsigned = default;
        largeUnsigned.vt = DispatchObject.VT_UI4;
        largeUnsigned.lVal = unchecked((int)0xFFFFFFFF);
        Assert.AreEqual(4294967295L, DispatchObject.VariantToObject(ref largeUnsigned));

        NativeVariant i8 = default;
        i8.vt = DispatchObject.VT_I8;
        i8.llVal = 1L << 40;
        Assert.AreEqual(1L << 40, DispatchObject.VariantToObject(ref i8));
    }

    [TestMethod]
    public void VariantToObjectConvertsDecimalThroughString()
    {
        // DECIMAL overlays the whole VARIANT: wReserved/vt, scale, sign, Hi32, Lo64. 12345 with scale 2 is 123.45.
        NativeVariant value = default;
        byte* bytes = (byte*)&value;
        value.vt = DispatchObject.VT_DECIMAL;
        bytes[2] = 2;
        bytes[3] = 0;
        *(uint*)(bytes + 4) = 0;
        *(ulong*)(bytes + 8) = 12345;

        object? converted = DispatchObject.VariantToObject(ref value);

        string text = Assert.IsInstanceOfType<string>(converted);
        Assert.AreEqual("12345", new string(text.Where(char.IsDigit).ToArray()));
    }

    [TestMethod]
    public void VariantToObjectConvertsTwoDimensionalArrayToZeroBasedMatrix()
    {
        // Mirrors Excel's Range.Value2: rows first, lower bounds of 1.
        SafeArrayBound* bounds = stackalloc SafeArrayBound[2];
        bounds[0] = new SafeArrayBound { cElements = 2, lLbound = 1 };
        bounds[1] = new SafeArrayBound { cElements = 3, lLbound = 1 };
        nint psa = SafeArrayCreate(DispatchObject.VT_VARIANT, 2, bounds);
        Assert.AreNotEqual(nint.Zero, psa);

        NativeVariant text = default;
        text.vt = DispatchObject.VT_BSTR;
        text.ptrVal = Marshal.StringToBSTR("a");
        PutElement(psa, 1, 1, ref text);
        Marshal.FreeBSTR(text.ptrVal);

        NativeVariant real = default;
        real.vt = DispatchObject.VT_R8;
        real.dblVal = 1.5;
        PutElement(psa, 1, 2, ref real);

        NativeVariant flag = default;
        flag.vt = DispatchObject.VT_BOOL;
        flag.iVal = -1;
        PutElement(psa, 1, 3, ref flag);

        NativeVariant empty = default;
        PutElement(psa, 2, 1, ref empty);

        NativeVariant error = default;
        error.vt = DispatchObject.VT_ERROR;
        error.lVal = unchecked((int)0x800A07FA);
        PutElement(psa, 2, 2, ref error);

        NativeVariant date = default;
        date.vt = DispatchObject.VT_DATE;
        date.dblVal = 45000.0;
        PutElement(psa, 2, 3, ref date);

        NativeVariant array = default;
        array.vt = DispatchObject.VT_ARRAY | DispatchObject.VT_VARIANT;
        array.ptrVal = psa;

        object?[,]? matrix = DispatchObject.VariantToObject(ref array) as object?[,];

        Assert.IsNotNull(matrix);
        Assert.AreEqual(0, matrix.GetLowerBound(0));
        Assert.AreEqual(0, matrix.GetLowerBound(1));
        Assert.AreEqual(2, matrix.GetLength(0));
        Assert.AreEqual(3, matrix.GetLength(1));
        Assert.AreEqual("a", matrix[0, 0]);
        Assert.AreEqual(1.5, matrix[0, 1]);
        Assert.AreEqual(true, matrix[0, 2]);
        Assert.IsNull(matrix[1, 0]);
        Assert.AreEqual(unchecked((int)0x800A07FA), matrix[1, 1]);
        Assert.AreEqual(new DateTime(2023, 3, 15), matrix[1, 2]);
        Assert.AreEqual(DispatchObject.VT_EMPTY, array.vt, "The consumed VARIANT must be cleared.");
    }

    [TestMethod]
    public void VariantToObjectRejectsUnsupportedArrays()
    {
        SafeArrayBound* bounds = stackalloc SafeArrayBound[3];
        bounds[0] = new SafeArrayBound { cElements = 1, lLbound = 0 };
        bounds[1] = new SafeArrayBound { cElements = 1, lLbound = 0 };
        bounds[2] = new SafeArrayBound { cElements = 1, lLbound = 0 };
        NativeVariant threeDimensional = default;
        threeDimensional.vt = DispatchObject.VT_ARRAY | DispatchObject.VT_VARIANT;
        threeDimensional.ptrVal = SafeArrayCreate(DispatchObject.VT_VARIANT, 3, bounds);
        Assert.AreNotEqual(nint.Zero, threeDimensional.ptrVal);
        Assert.ThrowsExactly<NotSupportedException>(() => DispatchObject.VariantToObject(ref threeDimensional));

        SafeArrayBound* oneBound = stackalloc SafeArrayBound[1];
        oneBound[0] = new SafeArrayBound { cElements = 2, lLbound = 0 };
        NativeVariant integers = default;
        integers.vt = DispatchObject.VT_ARRAY | DispatchObject.VT_I4;
        integers.ptrVal = SafeArrayCreate(DispatchObject.VT_I4, 1, oneBound);
        Assert.AreNotEqual(nint.Zero, integers.ptrVal);
        Assert.ThrowsExactly<NotSupportedException>(() => DispatchObject.VariantToObject(ref integers));
    }

    private static void PutElement(nint psa, int row, int column, ref NativeVariant element)
    {
        int* indexes = stackalloc int[2];
        indexes[0] = row;
        indexes[1] = column;

        fixed (NativeVariant* pElement = &element)
            Assert.AreEqual(0, SafeArrayPutElement(psa, indexes, pElement));
    }

    private static void RunSta(Action action)
    {
        ExceptionDispatchInfo? failure = null;

        Thread thread = new(() =>
        {
            int initResult = DispatchObject.CoInitializeApartmentThreaded();

            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
            finally
            {
                if (initResult is 0 or 1)
                    DispatchObject.CoUninitializeApartment();
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        failure?.Throw();
    }
}
