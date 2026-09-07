using UnityEditor;
using UnityEngine;

//작성자 : 김형진

[CustomEditor(typeof(KinematicCharacterController))]
public class KCCEditor : Editor
{
    // ── Foldout 상태 ──
    private bool capsuleFoldout = true;
    private bool collisionFoldout = true;
    private bool debugFoldout = false;

    // ── 컬러 팔레트 ──
    private static readonly Color accentColor = new Color(0.47f, 0.87f, 0.47f);        // 연두
    private static readonly Color accentColorDim = new Color(0.47f, 0.87f, 0.47f, 0.15f); // 연두 (흐림)
    private static readonly Color headerBg = new Color(0.18f, 0.18f, 0.18f);
    private static readonly Color sectionBg = new Color(0.22f, 0.22f, 0.22f);
    private static readonly Color groundedBg = new Color(0.15f, 0.38f, 0.15f);
    private static readonly Color airborneBg = new Color(0.18f, 0.22f, 0.38f);
    private static readonly Color warningBg = new Color(0.38f, 0.28f, 0.08f);
    private static readonly Color warningText = new Color(1.0f, 0.80f, 0.25f);

    // ── SerializedProperty 캐시 ──
    private SerializedProperty propRadius;
    private SerializedProperty propHeight;
    private SerializedProperty propCenter;
    private SerializedProperty propCollisionLayer;
    private SerializedProperty propGroundLayer;
    private SerializedProperty propSkinWidth;
    private SerializedProperty propMaxSlopeAngle;
    private SerializedProperty propStepOffset;

    private void OnEnable()
    {
        propRadius = serializedObject.FindProperty("Radius");
        propHeight = serializedObject.FindProperty("Height");
        propCenter = serializedObject.FindProperty("Center");
        propCollisionLayer = serializedObject.FindProperty("CollisionLayer");
        propGroundLayer = serializedObject.FindProperty("GroundLayer");
        propSkinWidth = serializedObject.FindProperty("SkinWidth");
        propMaxSlopeAngle = serializedObject.FindProperty("MaxSlopeAngle");
        propStepOffset = serializedObject.FindProperty("StepOffset");
    }

    public override void OnInspectorGUI()
    {
        var kcc = (KinematicCharacterController)target;
        serializedObject.Update();

        DrawTitleBar();

        if (Application.isPlaying)
            DrawRuntimeStatus(kcc);

        DrawCapsuleSection();
        DrawCollisionSection();
        DrawDebugSection(kcc);
        DrawWarnings(kcc);

        serializedObject.ApplyModifiedProperties();
    }

    // ────────────────────────────────────────────
    // 타이틀 바
    // ────────────────────────────────────────────
    private void DrawTitleBar()
    {
        EditorGUILayout.Space(4);

        Rect rect = EditorGUILayout.GetControlRect(false, 34);
        EditorGUI.DrawRect(rect, headerBg);

        // 왼쪽 연두 강조선
        EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4, rect.height), accentColor);

        var style = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleCenter
        };
        style.normal.textColor = accentColor;

        EditorGUI.LabelField(rect, "  Kinematic Character Controller", style);
        EditorGUILayout.Space(2);
    }

    // ────────────────────────────────────────────
    // 런타임 상태 표시
    // ────────────────────────────────────────────
    private void DrawRuntimeStatus(KinematicCharacterController kcc)
    {
        bool grounded = kcc.isGrounded;

        Rect rect = EditorGUILayout.GetControlRect(false, 26);
        EditorGUI.DrawRect(rect, grounded ? groundedBg : airborneBg);

        // 상태 텍스트
        var style = new GUIStyle(EditorStyles.boldLabel)
        {
            alignment = TextAnchor.MiddleCenter
        };
        style.normal.textColor = grounded ? accentColor : new Color(0.6f, 0.75f, 1f);

        EditorGUI.LabelField(rect, grounded ? "▲  GROUNDED" : "▼  AIRBORNE", style);

        EditorGUILayout.Space(4);
        Repaint(); // 매 프레임 갱신
    }

    // ────────────────────────────────────────────
    // 섹션 헤더 (Foldout)
    // ────────────────────────────────────────────
    private bool DrawSectionHeader(string label, bool foldout)
    {
        EditorGUILayout.Space(3);

        Rect rect = EditorGUILayout.GetControlRect(false, 24);
        EditorGUI.DrawRect(rect, sectionBg);

        // 연두 왼쪽 바
        EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3, rect.height), accentColor);

        // Foldout
        var style = new GUIStyle(EditorStyles.foldout)
        {
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = Color.white;
        style.onNormal.textColor = accentColor;
        style.focused.textColor = accentColor;
        style.active.textColor = accentColor;

        Rect labelRect = new Rect(rect.x + 12, rect.y + 2, rect.width - 12, rect.height);
        return EditorGUI.Foldout(labelRect, foldout, "  " + label, true, style);
    }

    // ────────────────────────────────────────────
    // 캡슐 설정
    // ────────────────────────────────────────────
    private void DrawCapsuleSection()
    {
        capsuleFoldout = DrawSectionHeader("Capsule Settings", capsuleFoldout);
        if (!capsuleFoldout) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(3);

        DrawField(propRadius, "Radius", "캡슐 반지름");
        DrawField(propHeight, "Height", "캡슐 전체 높이");
        DrawField(propCenter, "Center", "캡슐 중심 오프셋");

        EditorGUILayout.Space(3);
        EditorGUI.indentLevel--;
    }

    // ────────────────────────────────────────────
    // 충돌 설정
    // ────────────────────────────────────────────
    private void DrawCollisionSection()
    {
        collisionFoldout = DrawSectionHeader("Collision Settings", collisionFoldout);
        if (!collisionFoldout) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(3);

        DrawField(propCollisionLayer, "Collision Layer", "몸으로 막히는(충돌 판정) 레이어");
        DrawField(propGroundLayer, "Ground Layer",
            "밟고 설 수 있는 레이어. 접지 판정 / 계단 윗면 / SnapDown에만 쓴다.\n" +
            "여기서 뺀 레이어는 몸으로는 계속 막히지만 그 위에 올라설 수는 없다 (예: 적 레이어).\n" +
            "비워두면 Collision Layer를 그대로 쓴다.");
        DrawField(propSkinWidth, "Skin Width", "충돌체 피부 두께 (권장: 0.02 ~ 0.08)");
        DrawField(propMaxSlopeAngle, "Max Slope Angle", "지상 판정 최대 경사각 (권장: 45~60)");
        DrawField(propStepOffset, "Step Offset", "계단 올라가기 허용 높이");

        EditorGUILayout.Space(3);
        EditorGUI.indentLevel--;
    }

    // ────────────────────────────────────────────
    // 디버그 정보 (런타임 한정)
    // ────────────────────────────────────────────
    private void DrawDebugSection(KinematicCharacterController kcc)
    {
        debugFoldout = DrawSectionHeader("Debug Info", debugFoldout);
        if (!debugFoldout) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(3);

        if (Application.isPlaying)
        {
            // isGrounded 색깔 박스
            DrawReadOnlyBool("isGrounded", kcc.isGrounded);
        }
        else
        {
            DrawInfoBox("플레이 모드에서 런타임 상태를 확인할 수 있어요.");
        }

        EditorGUILayout.Space(3);
        EditorGUI.indentLevel--;
    }

    // ────────────────────────────────────────────
    // 경고 메시지
    // ────────────────────────────────────────────
    private void DrawWarnings(KinematicCharacterController kcc)
    {
        EditorGUILayout.Space(4);

        if (propMaxSlopeAngle != null && propMaxSlopeAngle.floatValue <= 0f)
        {
            Rect rect = EditorGUILayout.GetControlRect(false, 38);
            EditorGUI.DrawRect(rect, warningBg);

            // 왼쪽 경고 바
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3, rect.height), warningText);

            var style = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };
            style.normal.textColor = warningText;

            Rect labelRect = new Rect(rect.x + 10, rect.y + 4, rect.width - 14, rect.height);
            EditorGUI.LabelField(labelRect,
                "⚠  MaxSlopeAngle 이 0이에요.\n평지도 경사로 판정됩니다. 권장값: 45 ~ 60",
                style);
        }

        // GroundLayer는 비어 있으면 CollisionLayer로 폴백한다(기존 프리팹이 바닥을 잃지 않도록).
        // 그래서 "설정을 안 한 것"과 "설정했는데 안 먹는 것"이 겉보기에 똑같아진다 - 그 차이를 여기서 알린다.
        if (propGroundLayer != null && propGroundLayer.intValue == 0)
        {
            Rect rect = EditorGUILayout.GetControlRect(false, 38);
            EditorGUI.DrawRect(rect, warningBg);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3, rect.height), warningText);

            var style = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };
            style.normal.textColor = warningText;

            Rect labelRect = new Rect(rect.x + 10, rect.y + 4, rect.width - 14, rect.height);
            EditorGUI.LabelField(labelRect,
                "⚠  Ground Layer 가 비어 있어 Collision Layer 를 그대로 씁니다.\n적/다른 캐릭터 위에 올라설 수 있어요.",
                style);
        }

        if (propSkinWidth != null && propSkinWidth.floatValue <= 0f)
        {
            Rect rect = EditorGUILayout.GetControlRect(false, 28);
            EditorGUI.DrawRect(rect, warningBg);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3, rect.height), warningText);

            var style = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };
            style.normal.textColor = warningText;

            Rect labelRect = new Rect(rect.x + 10, rect.y + 6, rect.width - 14, rect.height);
            EditorGUI.LabelField(labelRect,
                "⚠  SkinWidth 가 0이에요. 충돌 판정이 불안정해질 수 있어요.",
                style);
        }

        EditorGUILayout.Space(4);
    }

    // ────────────────────────────────────────────
    // 유틸리티
    // ────────────────────────────────────────────

    // 필드 + 툴팁 표시
    private void DrawField(SerializedProperty prop, string label, string tooltip)
    {
        if (prop == null) return;
        EditorGUILayout.PropertyField(prop, new GUIContent(label, tooltip));
    }

    // 읽기 전용 bool 표시 (색깔 박스)
    private void DrawReadOnlyBool(string label, bool value)
    {
        Rect rect = EditorGUILayout.GetControlRect(false, 20);

        // 레이블
        Rect labelRect = new Rect(rect.x, rect.y, EditorGUIUtility.labelWidth, rect.height);
        EditorGUI.LabelField(labelRect, label);

        // 값 박스
        Rect valueRect = new Rect(rect.x + EditorGUIUtility.labelWidth, rect.y,
                                  rect.width - EditorGUIUtility.labelWidth, rect.height);
        EditorGUI.DrawRect(valueRect, value ? new Color(0.15f, 0.4f, 0.15f) : new Color(0.3f, 0.15f, 0.15f));

        var style = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };
        style.normal.textColor = value ? accentColor : new Color(1f, 0.4f, 0.4f);
        EditorGUI.LabelField(valueRect, value ? "true" : "false", style);
    }

    // 안내 메시지 박스
    private void DrawInfoBox(string message)
    {
        Rect rect = EditorGUILayout.GetControlRect(false, 24);
        EditorGUI.DrawRect(rect, new Color(0.2f, 0.2f, 0.2f));
        EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3, rect.height), accentColorDim * 3f);

        var style = new GUIStyle(EditorStyles.miniLabel);
        style.normal.textColor = new Color(0.6f, 0.6f, 0.6f);

        Rect labelRect = new Rect(rect.x + 10, rect.y + 4, rect.width - 14, rect.height);
        EditorGUI.LabelField(labelRect, message, style);
    }
}