using Simple_QR_Code_Maker.Models;
using System.Diagnostics;

namespace Simple_QR_Code_Maker.Helpers;

public static class ExcelSpreadsheetHelper
{
    private static readonly HashSet<string> SupportedExtensions =
    [
    with(StringComparer.OrdinalIgnoreCase),
        ".csv",
        ".tsv",
        ".xlsx",
        ".xls",
    ];

    private static readonly object Missing = DispatchObject.Missing;
    private static bool? _cachedAvailability;

    public static Task<bool> CheckIsAvailableAsync()
    {
        if (_cachedAvailability.HasValue)
            return Task.FromResult(_cachedAvailability.Value);

        return RunStaAsync(() =>
        {
            try
            {
                _cachedAvailability = DispatchObject.IsProgIdRegistered("Excel.Application");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Excel availability check failed: {ex.Message}");
                _cachedAvailability = false;
            }

            return _cachedAvailability.Value;
        });
    }

    public static async Task<SpreadsheetReadResult> ReadAsync(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("A spreadsheet file path is required.", nameof(filePath));

        string extension = Path.GetExtension(filePath);
        if (!SupportedExtensions.Contains(extension))
            throw new NotSupportedException($"Unsupported spreadsheet file type: {extension}");

        CrashReporting.AddAction($"Reading {extension} spreadsheet");
        return extension.ToLowerInvariant() switch
        {
            ".csv" => await DelimitedSpreadsheetHelper.ReadAsync(filePath, ','),
            ".tsv" => await DelimitedSpreadsheetHelper.ReadAsync(filePath, '\t'),
            ".xlsx" or ".xls" => await ReadWorkbookRowsAsync(filePath),
            _ => throw new NotSupportedException($"Unsupported spreadsheet file type: {extension}"),
        };
    }

    public static async Task WriteGeneratedIdsAsync(string filePath, SpreadsheetIdWriteRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(request);

        string extension = Path.GetExtension(filePath);
        if (!SupportedExtensions.Contains(extension))
            throw new NotSupportedException($"Unsupported spreadsheet file type: {extension}");

        CrashReporting.AddAction($"Writing IDs to {extension} spreadsheet");
        switch (extension.ToLowerInvariant())
        {
            case ".csv":
                await DelimitedSpreadsheetHelper.WriteGeneratedIdsAsync(filePath, ',', request);
                break;
            case ".tsv":
                await DelimitedSpreadsheetHelper.WriteGeneratedIdsAsync(filePath, '\t', request);
                break;
            case ".xlsx":
            case ".xls":
                await WriteWorkbookGeneratedIdsAsync(filePath, request);
                break;
            default:
                throw new NotSupportedException($"Unsupported spreadsheet file type: {extension}");
        }
    }

    private static async Task<SpreadsheetReadResult> ReadWorkbookRowsAsync(string filePath)
    {
        if (!await CheckIsAvailableAsync())
            throw new InvalidOperationException("Microsoft Excel is not installed.");

        return await RunStaAsync(() => ReadWorkbookRowsInternal(filePath));
    }

    private static async Task WriteWorkbookGeneratedIdsAsync(string filePath, SpreadsheetIdWriteRequest request)
    {
        if (!await CheckIsAvailableAsync())
            throw new InvalidOperationException("Microsoft Excel is not installed.");

        await RunStaAsync<object?>(() =>
        {
            WriteWorkbookGeneratedIdsInternal(filePath, request);
            return null;
        });
    }

    private static DispatchObject CreateExcelApplication()
    {
        if (!DispatchObject.IsProgIdRegistered("Excel.Application"))
            throw new InvalidOperationException("Microsoft Excel is not installed.");

        return DispatchObject.CreateFromProgId("Excel.Application");
    }

    private static SpreadsheetReadResult ReadWorkbookRowsInternal(string filePath)
    {
        DispatchObject? application = null;
        DispatchObject? workbooks = null;
        DispatchObject? workbook = null;
        DispatchObject? worksheets = null;
        DispatchObject? worksheet = null;
        DispatchObject? usedRange = null;
        DispatchObject? rowsCollection = null;
        DispatchObject? columnsCollection = null;
        DispatchObject? cellsCollection = null;

        try
        {
            application = CreateExcelApplication();

            SetProperty(application, "Visible", false);
            SetProperty(application, "DisplayAlerts", false);
            SetProperty(application, "ScreenUpdating", false);
            SetProperty(application, "EnableEvents", false);

            workbooks = GetProperty(application, "Workbooks") as DispatchObject;
            workbook = InvokeMethod(
                workbooks,
                "Open",
                filePath,
                0,
                true,
                Missing,
                Missing,
                Missing,
                true,
                Missing,
                Missing,
                Missing,
                Missing,
                Missing,
                Missing,
                true,
                Missing) as DispatchObject;

            worksheets = GetProperty(workbook, "Worksheets") as DispatchObject;
            if (worksheets is null)
                return new SpreadsheetReadResult
                {
                    Rows = [],
                };
            worksheet = GetFirstWorksheetWithData(worksheets)
                ?? throw new InvalidOperationException("Unable to find a worksheet with data.");

            usedRange = GetProperty(worksheet, "UsedRange") as DispatchObject;
            rowsCollection = GetProperty(usedRange, "Rows") as DispatchObject;
            columnsCollection = GetProperty(usedRange, "Columns") as DispatchObject;
            cellsCollection = GetProperty(usedRange, "Cells") as DispatchObject;

            int rowCount = Convert.ToInt32(GetProperty(rowsCollection, "Count"));
            int columnCount = Convert.ToInt32(GetProperty(columnsCollection, "Count"));

            if (rowCount <= 0 || columnCount <= 0)
                return new SpreadsheetReadResult
                {
                    Rows = [],
                };

            List<SpreadsheetSourceRow> rows = [with(rowCount)];

            if (cellsCollection is not null)
            {
                for (int row = 1; row <= rowCount; row++)
                {
                    List<string> currentRow = [with(columnCount)];
                    bool hasContent = false;

                    for (int column = 1; column <= columnCount; column++)
                    {
                        string cellText = GetDisplayedCellText(cellsCollection, row, column);
                        if (!string.IsNullOrWhiteSpace(cellText))
                            hasContent = true;

                        currentRow.Add(cellText);
                    }

                    if (hasContent)
                    {
                        rows.Add(new SpreadsheetSourceRow
                        {
                            SourceRowIndex = row - 1,
                            Cells = currentRow,
                        });
                    }
                }
            }

            return new SpreadsheetReadResult
            {
                Rows = rows,
            };
        }
        finally
        {
            TryInvokeMethod(workbook, "Close", false);
            TryInvokeMethod(application, "Quit");

            cellsCollection?.Dispose();
            columnsCollection?.Dispose();
            rowsCollection?.Dispose();
            usedRange?.Dispose();
            worksheet?.Dispose();
            worksheets?.Dispose();
            workbook?.Dispose();
            workbooks?.Dispose();
            application?.Dispose();
        }
    }

    private static void WriteWorkbookGeneratedIdsInternal(string filePath, SpreadsheetIdWriteRequest request)
    {
        DispatchObject? application = null;
        DispatchObject? workbooks = null;
        DispatchObject? workbook = null;
        DispatchObject? worksheets = null;
        DispatchObject? worksheet = null;
        DispatchObject? usedRange = null;
        DispatchObject? cellsCollection = null;

        try
        {
            application = CreateExcelApplication();

            SetProperty(application, "Visible", false);
            SetProperty(application, "DisplayAlerts", false);
            SetProperty(application, "ScreenUpdating", false);
            SetProperty(application, "EnableEvents", false);

            workbooks = GetProperty(application, "Workbooks") as DispatchObject;
            workbook = InvokeMethod(
                workbooks,
                "Open",
                filePath,
                0,
                false,
                Missing,
                Missing,
                Missing,
                true,
                Missing,
                Missing,
                Missing,
                Missing,
                Missing,
                Missing,
                true,
                Missing) as DispatchObject;

            worksheets = GetProperty(workbook, "Worksheets") as DispatchObject;
            worksheet = (worksheets is null
                ? null
                : GetFirstWorksheetWithData(worksheets)) ?? throw new InvalidOperationException("Unable to find a worksheet with data.");
            usedRange = GetProperty(worksheet, "UsedRange") as DispatchObject;
            int startRow = Convert.ToInt32(GetProperty(usedRange, "Row"));
            int startColumn = Convert.ToInt32(GetProperty(usedRange, "Column"));
            cellsCollection = GetProperty(worksheet, "Cells") as DispatchObject;

            int targetColumn = startColumn + request.IdColumnIndex;
            if (request.CreateIdColumn && request.FirstRowIsHeader)
                SetWorksheetCellText(cellsCollection, startRow, targetColumn, "id");

            foreach (SpreadsheetIdWriteRow row in request.Rows)
                SetWorksheetCellText(cellsCollection, startRow + row.SourceRowIndex, targetColumn, row.Value);

            InvokeMethod(workbook, "Save");
        }
        finally
        {
            TryInvokeMethod(workbook, "Close", false);
            TryInvokeMethod(application, "Quit");

            cellsCollection?.Dispose();
            usedRange?.Dispose();
            worksheet?.Dispose();
            worksheets?.Dispose();
            workbook?.Dispose();
            workbooks?.Dispose();
            application?.Dispose();
        }
    }

    private static DispatchObject? GetFirstWorksheetWithData(DispatchObject worksheets)
    {
        int count = Convert.ToInt32(GetProperty(worksheets, "Count"));

        for (int index = 1; index <= count; index++)
        {
            DispatchObject? worksheet = null;
            DispatchObject? usedRange = null;
            DispatchObject? rowsCollection = null;
            DispatchObject? columnsCollection = null;
            bool keepWorksheet = false;

            try
            {
                worksheet = GetIndexedProperty(worksheets, "Item", index) as DispatchObject;
                if (worksheet is null)
                    continue;

                usedRange = GetProperty(worksheet, "UsedRange") as DispatchObject;
                rowsCollection = GetProperty(usedRange, "Rows") as DispatchObject;
                columnsCollection = GetProperty(usedRange, "Columns") as DispatchObject;

                int rowCount = Convert.ToInt32(GetProperty(rowsCollection, "Count"));
                int columnCount = Convert.ToInt32(GetProperty(columnsCollection, "Count"));
                if (rowCount <= 0 || columnCount <= 0)
                    continue;

                object? value = GetProperty(usedRange, "Value2");
                if (value is null || !WorksheetHasData(value))
                    continue;

                keepWorksheet = true;
                return worksheet;
            }
            finally
            {
                columnsCollection?.Dispose();
                rowsCollection?.Dispose();
                usedRange?.Dispose();

                if (!keepWorksheet)
                    worksheet?.Dispose();
            }
        }

        return null;
    }

    private static bool WorksheetHasData(object value)
    {
        if (value is object?[,] cells)
        {
            for (int row = cells.GetLowerBound(0); row <= cells.GetUpperBound(0); row++)
            {
                for (int column = cells.GetLowerBound(1); column <= cells.GetUpperBound(1); column++)
                {
                    if (!string.IsNullOrWhiteSpace(cells[row, column]?.ToString()))
                        return true;
                }
            }

            return false;
        }

        return !string.IsNullOrWhiteSpace(value.ToString());
    }

    private static string GetDisplayedCellText(DispatchObject cellsCollection, int row, int column)
    {
        DispatchObject? cell = null;

        try
        {
            cell = GetIndexedProperty(cellsCollection, "Item", row, column) as DispatchObject;
            return GetProperty(cell, "Text")?.ToString() ?? string.Empty;
        }
        finally
        {
            cell?.Dispose();
        }
    }

    private static void SetWorksheetCellText(DispatchObject? cellsCollection, int row, int column, string value)
    {
        DispatchObject? cell = null;

        if (cellsCollection is null)
            return;

        try
        {
            cell = GetIndexedProperty(cellsCollection, "Item", row, column) as DispatchObject;
            SetProperty(cell ?? throw new InvalidOperationException("Unable to access worksheet cell."), "Value2", value);
        }
        finally
        {
            cell?.Dispose();
        }
    }

    private static object? GetProperty(DispatchObject? target, string propertyName)
    {
        ArgumentNullException.ThrowIfNull(target);

        return target.GetProperty(propertyName);
    }

    private static void SetProperty(DispatchObject target, string propertyName, object value)
    {
        target.SetProperty(propertyName, value);
    }

    private static object? GetIndexedProperty(DispatchObject target, string propertyName, params object[] indexes)
    {
        return target.GetProperty(propertyName, indexes);
    }

    private static object? InvokeMethod(DispatchObject? target, string methodName, params object[] args)
    {
        ArgumentNullException.ThrowIfNull(target);

        return target.Invoke(methodName, args);
    }

    private static void TryInvokeMethod(DispatchObject? target, string methodName, params object[] args)
    {
        if (target is null)
            return;

        try
        {
            InvokeMethod(target, methodName, args);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Excel cleanup '{methodName}' failed: {ex.Message}");
        }
    }

    private static Task<T> RunStaAsync<T>(Func<T> func)
    {
        TaskCompletionSource<T> completionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Thread thread = new(() =>
        {
            // S_OK (0) and S_FALSE (1) both require a matching CoUninitialize.
            int initResult = DispatchObject.CoInitializeApartmentThreaded();

            try
            {
                completionSource.SetResult(func());
            }
            catch (Exception ex)
            {
                completionSource.SetException(ex);
            }
            finally
            {
                if (initResult is 0 or 1)
                    DispatchObject.CoUninitializeApartment();
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        return completionSource.Task;
    }
}