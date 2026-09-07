using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using Newtonsoft.Json;
using ExcelDataReader;

/// <summary>
/// Excel → JSON & C# 클래스 자동 생성 에디터 툴 v2.2
/// 변경 사항:
///   1. 헤더/타입 행 순서 자동 감지 (뒤집혀 있어도 정상 처리)
///   2. 빈 셀 경고 — array 열 및 그룹핑 연속 행 제외
///   3. [Serializable] 제거 (JSON 역직렬화에 불필요)
///   4. C# 클래스 저장 경로 직접 지정 가능
///   5. 헤더·타입 모두 공란인 열은 JSON·C# 생성에서 제외
/// 작성자: 김형진
/// </summary>
public class ExcelToJsonConverter : EditorWindow
{
    // ── 알려진 타입 키워드 ────────────────────────
    private static readonly HashSet<string> _knownTypes =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "int", "float", "bool", "string", "array" };

    // ── UI 상태 ────────────────────────────────────
    private string _excelFilePath = string.Empty;
    private string _jsonSavePath = string.Empty;
    private string _csSavePath = string.Empty;
    private string _csOutputDir = string.Empty; // 사용자 지정 C# 저장 폴더

    [MenuItem("Tools/Excel To JSON Converter")]
    public static void ShowWindow() =>
        GetWindow<ExcelToJsonConverter>("Excel to JSON");

    // ── GUI ────────────────────────────────────────
    private void OnGUI()
    {
        GUILayout.Label("Ver. 2.2.0", EditorStyles.boldLabel);
        DrawLine();

        // ── 드래그앤드롭 영역 ─────────────────────
        var dragArea = GUILayoutUtility.GetRect(0f, 80f, GUILayout.ExpandWidth(true));
        GUI.Box(dragArea, "Drop Excel (.xlsx) here");
        HandleDragAndDrop(dragArea);

        GUILayout.Space(4);

        // ── 파일 선택 버튼 ────────────────────────
        if (GUILayout.Button("Select Excel File..."))
            SelectExcelFile();

        DrawLine();

        // ── 경로 표시 ─────────────────────────────
        DrawReadOnlyField("Selected Excel File:", _excelFilePath);
        DrawReadOnlyField("JSON Save Path:     ", _jsonSavePath);
        DrawReadOnlyField("C# Save Path:       ", _csSavePath);

        GUILayout.Space(4);

        // ── C# 출력 폴더 지정 ────────────────────
        GUILayout.BeginHorizontal();
        GUILayout.Label("C# Output Folder:   ", GUILayout.Width(150));
        GUI.enabled = false;
        GUILayout.TextField(
            string.IsNullOrEmpty(_csOutputDir) ? "(기본값: Assets/Scripts/Data/)" : _csOutputDir,
            GUILayout.ExpandWidth(true));
        GUI.enabled = true;
        if (GUILayout.Button("...", GUILayout.Width(28)))
            SelectCsOutputFolder();
        if (!string.IsNullOrEmpty(_csOutputDir))
            if (GUILayout.Button("↩", GUILayout.Width(24)))
                _csOutputDir = string.Empty;
        GUILayout.EndHorizontal();

        DrawLine();

        // ── 변환 버튼 ─────────────────────────────
        using (new EditorGUI.DisabledGroupScope(string.IsNullOrEmpty(_excelFilePath)))
        {
            if (GUILayout.Button("Save JSON As & Generate C# Class", GUILayout.Height(36)))
                SaveAndConvert();
        }
    }

    // ── 드래그앤드롭 처리 ─────────────────────────
    private void HandleDragAndDrop(Rect dropArea)
    {
        var e = Event.current;
        if (!dropArea.Contains(e.mousePosition)) return;

        switch (e.type)
        {
            case EventType.DragUpdated:
                DragAndDrop.visualMode = IsValidDragTarget()
                    ? DragAndDropVisualMode.Copy
                    : DragAndDropVisualMode.Rejected;
                e.Use();
                break;

            case EventType.DragPerform:
                if (!IsValidDragTarget()) break;
                DragAndDrop.AcceptDrag();
                foreach (var obj in DragAndDrop.objectReferences)
                {
                    var path = AssetDatabase.GetAssetPath(obj);
                    if (IsXlsx(path)) { SetExcelFile(path); break; }
                }
                e.Use();
                break;
        }
    }

    private bool IsValidDragTarget() =>
        DragAndDrop.objectReferences.Any(
            obj => IsXlsx(AssetDatabase.GetAssetPath(obj)));

    // ── 파일 선택 ─────────────────────────────────
    private void SelectExcelFile()
    {
        string path = EditorUtility.OpenFilePanel(
            "Select Excel File", Application.dataPath, "xlsx");
        if (string.IsNullOrEmpty(path)) return;

        if (path.StartsWith(Application.dataPath))
            path = "Assets" + path.Substring(Application.dataPath.Length);

        if (!IsXlsx(path))
        {
            EditorUtility.DisplayDialog("Error", ".xlsx 파일만 선택 가능합니다.", "OK");
            return;
        }
        SetExcelFile(path);
    }

    private void SelectCsOutputFolder()
    {
        string selected = EditorUtility.OpenFolderPanel(
            "C# 클래스 저장 폴더 선택", Application.dataPath, "");
        if (string.IsNullOrEmpty(selected)) return;

        if (selected.StartsWith(Application.dataPath))
            selected = "Assets" + selected.Substring(Application.dataPath.Length);

        _csOutputDir = selected;
        Repaint();
    }

    private void SetExcelFile(string path)
    {
        _excelFilePath = path;
        _jsonSavePath = string.Empty;
        _csSavePath = string.Empty;
        Repaint();
    }

    // ── 변환 실행 ─────────────────────────────────
    private void SaveAndConvert()
    {
        string fileName = Path.GetFileNameWithoutExtension(_excelFilePath);
        string initialPath = Path.Combine(Application.dataPath, "Resources/Data");
        Directory.CreateDirectory(initialPath);

        string jsonPath = EditorUtility.SaveFilePanel(
            "Save JSON As", initialPath, fileName, "json");
        if (string.IsNullOrEmpty(jsonPath)) return;

        _jsonSavePath = jsonPath;

        try
        {
            string fullExcelPath = Path.GetFullPath(_excelFilePath);
            var (rows, headers, types) = ReadExcel(fullExcelPath);

            if (rows == null)
            {
                EditorUtility.DisplayDialog("Error", "엑셀 파일을 읽을 수 없습니다.", "OK");
                return;
            }

            var jsonList = BuildJsonList(rows, headers, types);
            if (jsonList == null)
            {
                EditorUtility.DisplayDialog("Error",
                    "유효한 데이터가 없습니다. (3행 이상의 데이터가 필요합니다)", "OK");
                return;
            }

            File.WriteAllText(jsonPath,
                JsonConvert.SerializeObject(jsonList, Formatting.Indented),
                Encoding.UTF8);

            string csPath = GenerateCSharpClass(fileName, jsonList, headers, types);
            _csSavePath = csPath ?? string.Empty;

            AssetDatabase.Refresh();
            Repaint();

            string msg = $"JSON: {jsonPath}";
            if (!string.IsNullOrEmpty(csPath)) msg += $"\nC#:   {csPath}";
            EditorUtility.DisplayDialog("변환 완료", msg, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[ExcelToJson] 변환 중 오류 발생:\n{ex}");
            EditorUtility.DisplayDialog("Error", $"변환 실패:\n{ex.Message}", "OK");
        }
    }

    // ── 엑셀 읽기 ─────────────────────────────────
    private (List<string[]> rows, string[] headers, string[] types) ReadExcel(string fullPath)
    {
        using var stream = File.Open(fullPath, FileMode.Open,
                                     FileAccess.Read, FileShare.ReadWrite);
        using var reader = ExcelReaderFactory.CreateReader(stream);
        var ds = reader.AsDataSet();
        var table = ds.Tables[0];

        if (table.Rows.Count < 2)
            return (new List<string[]>(), Array.Empty<string>(), Array.Empty<string>());

        var row0 = table.Rows[0].ItemArray
            .Select(o => o?.ToString() ?? string.Empty).ToArray();
        var row1 = table.Rows[1].ItemArray
            .Select(o => o?.ToString() ?? string.Empty).ToArray();

        // ── 헤더/타입 행 자동 감지 ──────────────────
        // 모든 셀이 타입 키워드(or 빈값)인 행 = 타입 행
        bool row0IsTypes = row0.All(v => string.IsNullOrEmpty(v) || _knownTypes.Contains(v));
        bool row1IsTypes = row1.All(v => string.IsNullOrEmpty(v) || _knownTypes.Contains(v));

        string[] headers, types;
        if (row0IsTypes && !row1IsTypes)
        {
            // 뒤집힌 순서 → 자동 swap
            headers = row1;
            types = row0.Select(v => v.ToLower()).ToArray();
            Debug.LogWarning("[ExcelToJson] 1행과 2행 순서가 뒤집혀 있어 자동으로 교정했어요. " +
                             "(권장 형식: 1행=헤더, 2행=타입)");
        }
        else
        {
            // 정상 순서
            headers = row0;
            types = row1.Select(v => v.ToLower()).ToArray();
        }

        int arrayIdx = Array.FindIndex(types, t => t == "array");
        var rows = new List<string[]>();
        bool hasEmptyCell = false;

        for (int r = 2; r < table.Rows.Count; r++)
        {
            var row = table.Rows[r].ItemArray
                .Select(o => o?.ToString() ?? string.Empty).ToArray();

            // 1열이 비면 데이터 종료
            if (string.IsNullOrWhiteSpace(row[0])) break;

            // 빈 셀 경고: array 있는 시트의 배열 항목 필드(array 열 오른쪽)만 체크
            // array 없는 시트는 optional 필드가 있을 수 있으므로 경고 없음
            if (arrayIdx >= 0)
            {
                bool isContinuationRow = !int.TryParse(row[0], out _);
                if (isContinuationRow)
                {
                    for (int c = arrayIdx + 1; c < row.Length; c++)
                        if (string.IsNullOrWhiteSpace(row[c])) hasEmptyCell = true;
                }
            }

            rows.Add(row);
        }

        if (hasEmptyCell)
            EditorUtility.DisplayDialog("Warning",
                "배열 항목 필드에 빈 셀이 있어요. 데이터를 확인하세요.", "OK");

        return (rows, headers, types);
    }

    // ── 헤더·타입 모두 공란인 열인지 판별 ────────
    private bool IsEmptyColumn(string[] headers, string[] types, int c) =>
        string.IsNullOrWhiteSpace(headers[c]) && string.IsNullOrWhiteSpace(types[c]);

    // ── JSON 리스트 빌드 ──────────────────────────
    private List<Dictionary<string, object>> BuildJsonList(
        List<string[]> rows, string[] headers, string[] types)
    {
        if (rows == null || rows.Count == 0) return null;

        int arrayIdx = Array.FindIndex(types, t => t == "array");
        string arrayName = arrayIdx >= 0 ? headers[arrayIdx] : null;

        // array 없음: 행 단위 단순 변환 (1열 타입 무관)
        if (arrayIdx < 0)
        {
            var list = new List<Dictionary<string, object>>();
            foreach (var row in rows)
            {
                var dict = new Dictionary<string, object>();
                for (int c = 0; c < headers.Length; c++)
                {
                    // 헤더·타입 모두 공란이면 해당 열 스킵
                    if (IsEmptyColumn(headers, types, c)) continue;
                    dict[headers[c]] = ParseCell(row[c], types[c]);
                }
                list.Add(dict);
            }
            return list;
        }

        // array 있음: id 기준 그룹핑 (1열 int 필요)
        var idMap = new Dictionary<int, Dictionary<string, object>>();
        var idOrder = new List<int>();

        foreach (var row in rows)
        {
            if (!int.TryParse(row[0], out int id)) continue;

            if (!idMap.TryGetValue(id, out var top))
            {
                top = new Dictionary<string, object>();
                for (int c = 0; c < headers.Length; c++)
                {
                    if (c == arrayIdx) break;
                    // 헤더·타입 모두 공란이면 해당 열 스킵
                    if (IsEmptyColumn(headers, types, c)) continue;
                    top[headers[c]] = ParseCell(row[c], types[c]);
                }
                top[arrayName] = new List<Dictionary<string, object>>();
                idMap[id] = top;
                idOrder.Add(id);
            }

            var elem = new Dictionary<string, object>();
            for (int c = arrayIdx + 1; c < headers.Length; c++)
            {
                // 헤더·타입 모두 공란이면 해당 열 스킵
                if (IsEmptyColumn(headers, types, c)) continue;
                elem[headers[c]] = ParseCell(row[c], types[c]);
            }
            ((List<Dictionary<string, object>>)top[arrayName]).Add(elem);
        }

        return idOrder.Select(id => idMap[id]).ToList();
    }

    // ── 셀 파싱 ───────────────────────────────────
    private object ParseCell(string text, string type)
    {
        if (type == "array")
        {
            return text.Split(new[] { ',', '|' }, StringSplitOptions.RemoveEmptyEntries)
                       .Select(tok => (object)tok.Trim())
                       .ToList();
        }
        return ConvertSingle(text, type);
    }

    private object ConvertSingle(string txt, string type)
    {
        return type switch
        {
            "int" => int.TryParse(txt, out var i) ? i : 0,
            "float" => float.TryParse(txt, NumberStyles.Float,
                           CultureInfo.InvariantCulture, out var f) ? f : 0f,
            "bool" => bool.TryParse(txt, out var b) ? b : false,
            _ => string.IsNullOrWhiteSpace(txt) ? null : (object)txt
        };
    }

    // ── C# 클래스 생성 ────────────────────────────
    private string GenerateCSharpClass(
        string fileName,
        List<Dictionary<string, object>> jsonList,
        string[] headers,
        string[] types)
    {
        string className = ToClassName(fileName);

        // C# 저장 폴더: 사용자 지정 > 기본값
        // _csOutputDir은 "Assets/..." 상대경로로 저장되므로 프로젝트 루트 기준으로 절대경로 변환
        string csDir;
        if (string.IsNullOrEmpty(_csOutputDir))
        {
            csDir = Path.Combine(Application.dataPath, "Scripts/Data");
        }
        else
        {
            string projectRoot = Application.dataPath.Substring(
                0, Application.dataPath.Length - "Assets".Length);
            csDir = Path.GetFullPath(Path.Combine(projectRoot, _csOutputDir));
        }

        Directory.CreateDirectory(csDir);
        string csPath = Path.Combine(csDir, $"{className}.cs");

        if (File.Exists(csPath))
        {
            bool overwrite = EditorUtility.DisplayDialog(
                "File Exists",
                $"'{className}.cs' 파일이 이미 존재합니다. 덮어쓸까요?",
                "Yes", "No");
            if (!overwrite) return null;
        }

        int arrayIdx = Array.FindIndex(types, t => t == "array");
        string arrayName = arrayIdx >= 0 ? headers[arrayIdx] : null;

        var sb = new StringBuilder();
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using Newtonsoft.Json;");
        sb.AppendLine();

        // 메인 클래스 — [Serializable] 제거 (JSON 역직렬화에 불필요)
        // sample 딕셔너리는 BuildJsonList에서 이미 공란 열이 제외된 상태
        // 수정자: 상후 [클래스 생성부를 / 재변환 때마다 partial이 사라져 손으로 쓴 확장 파일(예: EnemyData.combat.cs)과 CS0260 충돌이 나서 / partial을 항상 붙여 출력하도록]
        sb.AppendLine($"public partial class {className}");
        sb.AppendLine("{");

        var sample = jsonList[0];
        foreach (var kv in sample)
        {
            string propName = kv.Key;
            if (propName == arrayName)
            {
                string itemTypeName = $"{ToClassName(arrayName)}Item";
                sb.AppendLine($"    public List<{itemTypeName}> {propName};");
            }
            else
            {
                sb.AppendLine($"    public {GetCSharpTypeName(kv.Value)} {propName};");
            }
        }
        sb.AppendLine("}");
        sb.AppendLine();

        // 중첩 Item 클래스
        if (arrayName != null
            && sample.TryGetValue(arrayName, out var nestedRaw)
            && nestedRaw is List<Dictionary<string, object>> nestedList
            && nestedList.Count > 0)
        {
            string itemTypeName = $"{ToClassName(arrayName)}Item";
            sb.AppendLine($"public class {itemTypeName}");
            sb.AppendLine("{");
            foreach (var kv in nestedList[0])
                sb.AppendLine($"    public {GetCSharpTypeName(kv.Value)} {kv.Key};");
            sb.AppendLine("}");
        }

        File.WriteAllText(csPath, sb.ToString(), Encoding.UTF8);
        Debug.Log($"[ExcelToJson] C# 클래스 생성 완료: {csPath}");
        return csPath;
    }

    // ── 헬퍼 ──────────────────────────────────────
    private string GetCSharpTypeName(object val) => val switch
    {
        int _ => "int",
        float _ => "float",
        bool _ => "bool",
        List<Dictionary<string, object>> _ => "List<object>",
        List<object> list when list.Count > 0 => $"List<{GetCSharpTypeName(list[0])}>",
        List<object> _ => "List<string>",
        _ => "string"
    };

    private string ToClassName(string raw)
    {
        var parts = raw.Split(new[] { '_', ' ', '-' }, StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(parts.Select(p =>
            p.Length == 0 ? p : char.ToUpper(p[0]) + p.Substring(1)));
    }

    private bool IsXlsx(string path) =>
        !string.IsNullOrEmpty(path) && path.EndsWith(".xlsx");

    private static void DrawReadOnlyField(string label, string value)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(150));
        GUI.enabled = false;
        GUILayout.TextField(value, GUILayout.ExpandWidth(true));
        GUI.enabled = true;
        GUILayout.EndHorizontal();
    }

    private static void DrawLine()
    {
        var rect = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(rect, Color.gray);
        GUILayout.Space(4);
    }
}