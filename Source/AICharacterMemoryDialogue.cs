using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using FairyGUI;
using UnityEngine;
public sealed class AICharacterMemoryDialogueEntry
{
	public void Init()
	{
		AICharacterMemoryDialogueRuntime.OnInit();
	}
}

public sealed class AICharacterMemoryDialogueFairyWindow : Window
{
	private const float WindowWidth = 1120f;
	private const float WindowHeight = 720f;
	private const float HeaderHeight = 44f;
	private const float ContentX = 12f;
	private const float ContentY = 50f;
	private const float CollapsedWidth = 92f;
	private const float CollapsedHeight = 44f;
	private const float MinWindowWidth = 350f;
	private const float MinWindowHeight = 250f;
	private const float RootSafeMargin = 0f;
	private const float ControlHeight = 34f;
	private const int MaxTransparencyPercent = 80;
	private const float MinWindowAlpha = 0.2f;
	private const float MinChatScrollGripSize = 36f;
	private GComponent panel;
	private GGraph background;
	private GGraph titleBar;
	private GGraph dragStrip;
	private GTextField dragHint;
	private GObject minButton;
	private readonly List<GObject> pageObjects = new List<GObject>();
	private readonly List<GObject> tabButtons = new List<GObject>();
	private GComponent chatBox;
	private GList chatList;
	private readonly Dictionary<int, GComponent> renderedChatRounds = new Dictionary<int, GComponent>();
	private readonly Dictionary<int, ChatRoundRenderState> renderedChatStates = new Dictionary<int, ChatRoundRenderState>();
	private readonly Dictionary<int, string> renderedChatFingerprints = new Dictionary<int, string>();
	private readonly List<int> renderedChatOrder = new List<int>();
	private GList settingsList;
	private GComponent settingsContent;
	private readonly float[] tabScrollPercY = new float[5];
	private GComponent inputOverlay;
	private int activeTab;
	private int providerIndex;
	private int modelIndex;
	private float headerControlsRight = 66f;
	private bool providerDropdownOpen;
	private bool modelDropdownOpen;
	private bool collapsed;
	private bool autoScroll = true;
	private bool debugDetailsMode;
	private bool showSummaryBubble = true;
	private Action repeatAction;
	private string lastChatFingerprint = "";
	private int lastDebugVersion = -1;
	private string lastChatLayoutFingerprint = "";
	private string cachedChatLayoutFingerprint = "";
	private bool chatLayoutFingerprintDirty = true;
	private readonly string[] providerNames = new string[] { "DeepSeek", "MIMO(Plan)", "MIMO(Token)" };
	private readonly string[][] modelNames = new string[][]
	{
		new string[] { "DeepSeek-V4-Flash", "DeepSeek-V4-Pro" },
		new string[] { "MIMO-V2.5", "MIMO-V2.5-Pro" },
		new string[] { "MIMO-V2.5", "MIMO-V2.5-Pro" }
	};
	private string apiTimeout = "30";
	private string userPromptPrefix = "";
	private string mimoPlanBaseUrl = "https://token-plan-cn.xiaomimimo.com/v1";
	private float rightTabsStartX = 66f;
	private int memoryChance = 30;
	private int monologueWeight = 30;
	private int companionTalkWeight = 70;
	private int memoryQuoteCount = 3;
	private string cooldownSeconds = "10";
	private string nearbyRange = "8";
	private int minRounds = 4;
	private int maxRounds = 6;
	private int minDialogueWords = 20;
	private int maxDialogueWords = 45;
	private int minSummaryWords = 40;
	private int maxSummaryWords = 70;
	private int commandEventWords = 20;
	private string bubbleDisplaySeconds = "4";
	private string replyBubbleGap = "1";
	private string dialogueGap = "5";
	private int opacityPercent = 30;
	private string fontSizeValue = "12";
	private string windowWidthValue = "400";
	private string windowHeightValue = "400";
	private int debugRowGap = 10;
	private int debugLabelWidth = 110;
	private int debugControlGap = 0;
	private int debugColumnGap = 60;
	private int debugSettingsLeft = 0;
	private int debugChatSidePadding = 0;
	private int debugChatVerticalPadding = 0;
	private int debugChatInnerGap = 12;
	private int debugChatRoundGap = 10;
	private int maxChatRounds = 10;
	private int debugSecondColumnOffset = -50;
	private static int currentUiFontSize = 18;
	private static int currentBodyFontSize = 18;
	private static float currentOpacityAlpha = 0.70f;

	private sealed class ChatRoundRenderState
	{
		public GComponent Round;
		public GGraph Frame;
		public GComponent TextTree;
		public readonly List<GComponent> Rows = new List<GComponent>();
		public readonly List<GTextField> TextFields = new List<GTextField>();
		public float TextWidth;
	}

	private struct UiRect
	{
		public float x;
		public float y;
		public float w;
		public float h;

		public UiRect(float x, float y, float w, float h)
		{
			this.x = x;
			this.y = y;
			this.w = w;
			this.h = h;
		}
	}

	private delegate void OverlayRowsDrawer(float leftX, float rowY, float labelW, float controlX, float controlW, float rowGap);

	private sealed class FormLayout
	{
		private readonly float x;
		private readonly float y;
		private readonly float rowHeight;
		private readonly float rowGap;
		private readonly float labelWidth;
		private readonly float controlGap;
		private readonly float columnGap;
		private readonly float columnWidth;
		private readonly float availableRight;

		public FormLayout(float x, float y, float rowHeight, float rowGap, float labelWidth, float controlGap, float columnGap, float columnWidth, float availableRight)
		{
			this.x = x;
			this.y = y;
			this.rowHeight = rowHeight;
			this.rowGap = rowGap;
			this.labelWidth = labelWidth;
			this.controlGap = controlGap;
			this.columnGap = columnGap;
			this.columnWidth = columnWidth;
			this.availableRight = availableRight;
		}

		public float RowY(int row)
		{
			return y + row * (rowHeight + rowGap);
		}

		public UiRect Label(int row)
		{
			float w = Math.Min(labelWidth, Math.Max(90f, availableRight - x));
			return new UiRect(x, RowY(row), w, rowHeight);
		}

		public UiRect Control(int row, float width)
		{
			float cx = x + labelWidth + controlGap;
			float w = Math.Min(width, Math.Max(60f, availableRight - cx));
			return new UiRect(cx, RowY(row), w, rowHeight);
		}

		public UiRect Column(int column, int row)
		{
			float cx = x + column * (columnWidth + columnGap);
			float w = Math.Min(columnWidth, Math.Max(80f, availableRight - cx));
			return new UiRect(cx, RowY(row), w, rowHeight);
		}
	}

	protected override void OnInit()
	{
		LoadSettings();
		SyncVisualState();
		panel = new GComponent();
		panel.SetSize(CurrentWindowWidth(), CurrentWindowHeight());
		panel.touchable = true;
		contentPane = panel;
		SetSize(panel.width, panel.height);
		modal = false;
		openani = false;

		background = new GGraph();
		background.DrawRect(panel.width, panel.height, 1, BorderColor(), WindowFillColor());
		background.touchable = true;
		panel.AddChild(background);

		titleBar = new GGraph();
		titleBar.DrawRect(panel.width, HeaderHeight, 0, Color.clear, TitleFillColor());
		titleBar.touchable = false;
		panel.AddChild(titleBar);

		dragStrip = new GGraph();
		dragStrip.DrawRect(panel.width, HeaderHeight, 0, Color.clear, new Color(0f, 0f, 0f, 0.01f));
		dragStrip.SetXY(0f, 0f);
		dragStrip.touchable = true;
		panel.AddChild(dragStrip);
		BindDragArea();
		onDragEnd.Add((EventCallback0)ClampPanelToRoot);

		dragHint = NewText("按住\n拖动", 10, new Color(0.96f, 0.88f, 0.62f, 1f));
		dragHint.touchable = false;
		dragHint.align = AlignType.Center;
		dragHint.verticalAlign = VertAlignType.Middle;
		dragHint.singleLine = false;
		panel.AddChild(dragHint);

		minButton = NewButton("缩小", 8f, 8f, MinButtonWidth(), 28f, delegate { ToggleCollapsed(); });
		panel.AddChild(minButton);

		RedrawChrome();
		SetButtonText(minButton, collapsed ? "展开" : "缩小");
		ShowTab(0);
		SetXY(Math.Max(RootSafeMargin, (GRoot.inst.width - panel.width) * 0.5f), Math.Max(RootSafeMargin, (GRoot.inst.height - panel.height) * 0.5f));
	}

	public AICharacterMemoryDialogueFairyWindow()
	{
	}

	public bool IsAttachedToRoot()
	{
		return panel != null && panel.parent != null && GRoot.inst != null;
	}

	private void ToggleCollapsed()
	{
		CloseInputOverlay();
		collapsed = !collapsed;
		SyncVisualState();
		ApplyWindowSize();
		RedrawChrome();
		SetButtonText(minButton, collapsed ? "展开" : "缩小");
		if (collapsed) ClearPage();
		else ShowTab(activeTab);
	}

	private void ApplyWindowSize()
	{
		float width = collapsed ? CollapsedWidth : CurrentWindowWidth();
		float height = collapsed ? CollapsedHeight : CurrentWindowHeight();
		SetSize(width, height);
		panel.SetSize(width, height);
		if (background != null)
		{
			background.DrawRect(width, height, 1, BorderColor(), WindowFillColor());
			background.SetSize(width, height);
		}
		if (titleBar != null)
		{
			titleBar.DrawRect(width, Math.Min(HeaderHeight, height), 0, Color.clear, TitleFillColor());
			titleBar.SetSize(width, Math.Min(HeaderHeight, height));
		}
		if (dragStrip != null)
		{
			dragStrip.visible = true;
			dragStrip.DrawRect(width, Math.Min(HeaderHeight, height), 0, Color.clear, new Color(0f, 0f, 0f, 0.01f));
			ApplyDragStripBounds(collapsed ? 66f : Math.Min(rightTabsStartX, headerControlsRight));
		}
		SetButtonSelected(minButton, false);
		RefreshMinButton();
		ClampPanelToRoot();
	}

	private void ClampPanelToRoot()
	{
		if (panel == null || GRoot.inst == null) return;
		float maxX = Math.Max(RootSafeMargin, GRoot.inst.width - panel.width - RootSafeMargin);
		float maxY = Math.Max(RootSafeMargin, GRoot.inst.height - panel.height - RootSafeMargin);
		SetXY(Math.Max(RootSafeMargin, Math.Min(x, maxX)), Math.Max(RootSafeMargin, Math.Min(y, maxY)));
	}

	private void ApplyDisplayChanges()
	{
		SaveActiveScrollPosition();
		InvalidateChatLayoutFingerprint();
		NormalizeDisplayValues();
		SaveSettings();
		SyncVisualState();
		ApplyWindowSize();
		RedrawChrome();
		if (!collapsed) ShowTab(activeTab);
	}

	private void NormalizeDisplayValues()
	{
		fontSizeValue = ParseIntClamped(fontSizeValue, 12, 12, 36).ToString();
		windowWidthValue = ((int)ParseFloatClamped(windowWidthValue, WindowWidth, MinWindowWidth, 1800f)).ToString();
		windowHeightValue = ((int)ParseFloatClamped(windowHeightValue, WindowHeight, MinWindowHeight, 1200f)).ToString();
		opacityPercent = ClampTransparencyPercent(opacityPercent);
	}

	private void RedrawChrome()
	{
		for (int i = 0; i < tabButtons.Count; i++)
		{
			GObject obj = tabButtons[i];
			if (obj != null && obj.parent != null) panel.RemoveChild(obj, true);
		}
		tabButtons.Clear();
		if (!collapsed) CreateTabs();
		else ApplyDragStripBounds(66f);
		RefreshMinButton();
		SetButtonSelected(minButton, false);
	}

	private float MinButtonWidth()
	{
		string text = collapsed ? "展开" : "缩小";
		return Math.Max(52f, EstimateTextWidth(text, Math.Max(12, GetUiFontSize() - 2)) + 26f);
	}

	private void RefreshMinButton()
	{
		if (minButton == null) return;
		string text = collapsed ? "展开" : "缩小";
		float width = MinButtonWidth();
		minButton.SetXY(8f, 8f);
		minButton.SetSize(width, 28f);
		SetButtonText(minButton, text);
		GTextField label = minButton.data2 as GTextField;
		if (label != null)
		{
			label.fontsize = Math.Max(12, GetUiFontSize() - 2);
			label.SetSize(width, 28f);
		}
		GGraph bg = minButton.data as GGraph;
		if (bg != null)
		{
			bg.SetSize(width, 28f);
			bg.DrawRect(width, 28f, 1, ButtonBorderColor(), ButtonFillColor(false));
		}
	}

	private void CreateTabs()
	{
		string[] tabs = new string[] { "聊天", "AI", "触发", "气泡", "显示" };
		float gap = 4f;
		float maxRight = CurrentWindowWidth() - 10f;
		float totalWidth = 0f;
		float[] widths = new float[tabs.Length];
		for (int i = 0; i < tabs.Length; i++)
		{
			widths[i] = Math.Max(42f, EstimateTextWidth(tabs[i], Math.Max(12, GetUiFontSize() - 2)) + 22f);
			totalWidth += widths[i];
			if (i > 0) totalWidth += gap;
		}
		float x = Math.Max(66f, maxRight - totalWidth);
		rightTabsStartX = x;
		for (int i = 0; i < tabs.Length; i++)
		{
			int tab = i;
			float tabWidth = widths[i];
			tabWidth = Math.Min(tabWidth, Math.Max(36f, maxRight - x));
			AddTabButton(NewButton(tabs[i], x, 8f, tabWidth, 28f, delegate { ShowTab(tab); }));
			x += tabWidth + gap;
			if (x >= maxRight) break;
		}
		headerControlsRight = Math.Min(maxRight, x + 2f);
		ApplyDragStripBounds(Math.Min(rightTabsStartX, headerControlsRight));
	}

	private void ApplyDragStripBounds(float startX)
	{
		if (dragStrip == null || panel == null) return;
		float headerHeight = Math.Min(HeaderHeight, panel.height);
		float x = collapsed ? MinButtonWidth() + 10f : 66f;
		float right = collapsed ? panel.width : Math.Max(x + 8f, Math.Min(startX - 4f, panel.width));
		float width = Math.Max(8f, right - x);
		dragStrip.SetXY(x, 0f);
		dragStrip.SetSize(width, headerHeight);
		BindDragArea();
		if (dragHint != null)
		{
			int hintFontSize = Math.Max(10, Math.Min(16, GetUiFontSize() - 4));
			float hintWidth = Math.Min(46f, Math.Max(24f, width));
			dragHint.visible = collapsed && width >= 24f;
			dragHint.SetXY(x + Math.Max(0f, (width - hintWidth) * 0.5f), 6f);
			dragHint.SetSize(hintWidth, 32f);
			dragHint.fontsize = hintFontSize;
		}
	}

	private void BindDragArea()
	{
		if (dragStrip == null) return;
		dragStrip.touchable = true;
		dragStrip.draggable = false;
		dragArea = null;
		dragArea = dragStrip;
	}

	private void AddTabButton(GObject button)
	{
		panel.AddChild(button);
		tabButtons.Add(button);
	}

	private void ShowTab(int tab)
	{
		if (collapsed) return;
		CloseInputOverlay();
		SaveActiveScrollPosition();
		activeTab = tab;
		SyncVisualState();
		ApplyWindowSize();
		if (tab != 1)
		{
			providerDropdownOpen = false;
			modelDropdownOpen = false;
		}
		ClearPage();
		UpdateTabButtons();
		if (tab == 0) DrawChatPage();
		else if (tab == 1) DrawAiPage();
		else if (tab == 2) DrawTriggerPage();
		else if (tab == 3) DrawPlaybackPage();
		else DrawDisplayPage();
		RestoreActiveScrollPosition();
	}

	private void SaveActiveScrollPosition()
	{
		if (activeTab < 0 || activeTab >= tabScrollPercY.Length) return;
		GList list = activeTab == 0 ? chatList : settingsList;
		if (list != null && list.scrollPane != null)
		{
			tabScrollPercY[activeTab] = list.scrollPane.percY;
		}
	}

	private void RestoreActiveScrollPosition()
	{
		if (activeTab == 0)
		{
			RestoreChatScrollPosition();
			return;
		}
		if (settingsList != null && settingsList.scrollPane != null && activeTab >= 0 && activeTab < tabScrollPercY.Length)
		{
			UpdateSettingsScrollAbility();
			settingsList.EnsureBoundsCorrect();
			if (SettingsNeedsScroll()) settingsList.scrollPane.SetPercY(Math.Max(0f, Math.Min(1f, tabScrollPercY[activeTab])), false);
			else settingsList.scrollPane.SetPercY(0f, false);
			settingsList.scrollPane.UpdateScrollBarVisible();
		}
	}

	private void RestoreChatScrollPosition()
	{
		if (chatList == null || chatList.scrollPane == null || activeTab < 0 || activeTab >= tabScrollPercY.Length) return;
		chatList.EnsureBoundsCorrect();
		chatList.scrollPane.SetPercY(Math.Max(0f, Math.Min(1f, tabScrollPercY[activeTab])), false);
		chatList.scrollPane.UpdateScrollBarVisible();
	}

	private void UpdateTabButtons()
	{
		for (int i = 0; i < tabButtons.Count; i++)
		{
			SetButtonSelected(tabButtons[i], i == activeTab);
		}
	}

	private void ClearPage()
	{
		StopRepeat();
		for (int i = 0; i < pageObjects.Count; i++)
		{
			GObject obj = pageObjects[i];
			if (obj != null && obj.parent != null) obj.parent.RemoveChild(obj, true);
		}
		pageObjects.Clear();
		chatBox = null;
		chatList = null;
		settingsList = null;
		settingsContent = null;
	}

	private void DrawChatPage()
	{
		float chatY = ContentY;
		float chatH = CurrentContentHeight();
		if (string.IsNullOrEmpty(CurrentApiKey()))
		{
			float noticeH = Math.Max(ControlHeight, GetUiFontSize() + 14f);
			GTextField notice = NewText("请在上方的 AI 设置界面配置你的 API", GetUiFontSize(), new Color(0.96f, 0.86f, 0.62f, 1f));
			notice.SetXY(ContentX, ContentY);
			notice.SetSize(CurrentContentWidth(), noticeH);
			notice.autoSize = AutoSizeType.None;
			notice.align = AlignType.Center;
			notice.verticalAlign = VertAlignType.Middle;
			AddPage(notice);
			chatY += noticeH + 6f;
			chatH = Math.Max(20f, chatH - noticeH - 6f);
		}
		chatBox = new GComponent();
		chatBox.SetXY(ContentX, chatY);
		chatBox.SetSize(CurrentContentWidth(), chatH);
		chatBox.touchable = true;
		AddPage(chatBox);

		chatList = CreateList(0f, 0f, chatBox.width, chatBox.height);
		chatBox.AddChild(chatList);
		ConfigureListScroll(chatList);
		lastChatFingerprint = "";
		FillChatPreview();
	}

	public void RefreshRecords()
	{
		float entryStart = AICharacterMemoryDialogueRuntime.PerfTraceNowForUi();
		if (!collapsed && activeTab == 0 && chatList != null)
		{
			int debugVersion = AICharacterMemoryDialogueRuntime.DebugVersion;
			AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "RefreshRecordsEntry", entryStart, 8f, "debugVersion=" + debugVersion.ToString(CultureInfo.InvariantCulture));
			float layoutStart = AICharacterMemoryDialogueRuntime.PerfTraceNowForUi();
			string layoutFingerprint = BuildChatLayoutFingerprint();
			AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "RefreshRecordsLayoutFingerprint", layoutStart, 8f);
			if (!AICharacterMemoryDialogueRuntime.DebugModeSetting)
			{
				if (debugVersion == lastDebugVersion && string.Equals(layoutFingerprint, lastChatLayoutFingerprint, StringComparison.Ordinal))
				{
					AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "RefreshRecordsReturnNoChange", entryStart, 8f);
					return;
				}
				float snapshotStart = AICharacterMemoryDialogueRuntime.PerfTraceNowForUi();
				List<AICharacterMemoryDialogueRuntime.ChatRoundView> views = AICharacterMemoryDialogueRuntime.GetDebugWindowRoundViews();
				string chatFingerprint = BuildRoundViewsFingerprint(views);
				AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "ChatPreviewSnapshot", snapshotStart, 8f, "rounds=" + (views == null ? 0 : views.Count).ToString(CultureInfo.InvariantCulture));
				if (!string.Equals(chatFingerprint, lastChatFingerprint, StringComparison.Ordinal) || !string.Equals(layoutFingerprint, lastChatLayoutFingerprint, StringComparison.Ordinal))
				{
					SyncIncrementalChatPreview(views, layoutFingerprint);
				}
				lastDebugVersion = debugVersion;
				AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "RefreshRecordsDebugOffTotal", entryStart, 8f);
				return;
			}
			if (debugVersion != lastDebugVersion || !string.Equals(layoutFingerprint, lastChatLayoutFingerprint, StringComparison.Ordinal))
			{
				float snapshotStart = AICharacterMemoryDialogueRuntime.PerfTraceNowForUi();
				List<AICharacterMemoryDialogueRuntime.ChatRoundView> views = AICharacterMemoryDialogueRuntime.GetDebugWindowRoundViews();
				string chatFingerprint = BuildRoundViewsFingerprint(views);
				AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "ChatPreviewDebugSnapshot", snapshotStart, 8f, "rounds=" + (views == null ? 0 : views.Count).ToString(CultureInfo.InvariantCulture));
				if (!string.Equals(chatFingerprint, lastChatFingerprint, StringComparison.Ordinal) || !string.Equals(layoutFingerprint, lastChatLayoutFingerprint, StringComparison.Ordinal))
				{
					SyncIncrementalChatPreview(views, layoutFingerprint);
				}
				lastDebugVersion = debugVersion;
			}
			AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "RefreshRecordsDebugOnTotal", entryStart, 8f);
		}
	}

	public bool IsMouseOverWindow()
	{
		if (panel == null || collapsed && minButton == null)
		{
			return false;
		}
		float mouseX = Input.mousePosition.x;
		float mouseY = Screen.height - Input.mousePosition.y;
		return mouseX >= x && mouseX <= x + panel.width && mouseY >= y && mouseY <= y + panel.height;
	}

	private GList CreateList(float x, float y, float width, float height)
	{
		width = Math.Max(20f, width);
		height = Math.Max(20f, height);
		GList list = null;
		try
		{
			GComponent source = UIPackage.CreateObject("InGame", "CusList") as GComponent;
			list = FindFirstList(source);
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[AICharacterMemoryDialogue] Create CusList failed: " + ex.Message);
		}
		if (list == null) list = new GList();
		if (list.parent != null) list.parent.RemoveChild(list, false);
		list.relations.ClearAll();
		list.SetXY(x, y);
		list.SetSize(width, height);
		list.viewWidth = width;
		list.viewHeight = height;
		list.layout = ListLayoutType.SingleColumn;
		list.lineGap = 8;
		list.selectionMode = ListSelectionMode.None;
		list.align = AlignType.Left;
		ConfigureListScroll(list);
		return list;
	}

	private void ConfigureListScroll(GList list)
	{
		if (list == null) return;
		if (list.scrollPane != null)
		{
			list.scrollPane.mouseWheelEnabled = true;
			list.scrollPane.bouncebackEffect = false;
			list.scrollPane.scrollStep = 34f;
			list.scrollPane.SetPercX(0f, false);
		}
	}

	private static GList FindFirstList(GComponent root)
	{
		if (root == null) return null;
		for (int i = 0; i < root.numChildren; i++)
		{
			GObject child = root.GetChildAt(i);
			GList found = child as GList;
			if (found != null) return found;
			found = FindFirstList(child as GComponent);
			if (found != null) return found;
		}
		return null;
	}

	private void DrawAiPage()
	{
		DrawSettingsShell("AI");
		FormLayout form = NewForm();
		UiRect providerRect = form.Column(0, 0);
		providerRect.w = Math.Min(providerRect.w, AdaptiveChoiceWidth(providerNames, 150f, 220f));
		UiRect modelRect = new UiRect(providerRect.x + providerRect.w + debugColumnGap + debugSecondColumnOffset, providerRect.y, 260f, providerRect.h);
		modelRect.w = Math.Min(modelRect.w, Math.Max(80f, SettingsRight() - modelRect.x));
		modelRect.w = Math.Min(modelRect.w, AdaptiveChoiceWidth(CurrentModels(), 190f, 300f));
		AddDropdownField(providerRect, "AI供应商", providerNames, providerIndex, providerDropdownOpen, delegate { providerDropdownOpen = !providerDropdownOpen; modelDropdownOpen = false; ShowTab(activeTab); });
		AddDropdownField(modelRect, "模型", CurrentModels(), modelIndex, modelDropdownOpen, delegate { modelDropdownOpen = !modelDropdownOpen; providerDropdownOpen = false; ShowTab(activeTab); });
		AddInputField(form.Label(2), form.Control(2, 160f), "API Key", CurrentApiKey(), true, delegate(string value) { SetCurrentApiKey(value ?? ""); SaveSettings(); ShowTab(activeTab); });
		int nextRow = 3;
		AddTextInRect(form.Label(nextRow), "提示词系统", GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		AddButtonField(form.Control(nextRow, 180f), string.IsNullOrEmpty(userPromptPrefix) ? "点击填写" : "点击修改", ShowUserPromptPrefixSettings);
		nextRow++;
		AddNumericStringStepper(form.Label(nextRow), form.Control(nextRow, 220f), "最大等待秒数", apiTimeout, 0, 300, 5, delegate(string value) { apiTimeout = value; SaveSettings(); ShowTab(activeTab); });
		nextRow++;
		AddToggleField(form.Label(nextRow), form.Control(nextRow, 90f), "调试模式", debugDetailsMode, delegate(bool value) { debugDetailsMode = value; SaveSettings(); ShowTab(activeTab); });
		nextRow++;
		AddToggleField(form.Label(nextRow), form.Control(nextRow, 90f), "显示印象气泡", showSummaryBubble, delegate(bool value) { showSummaryBubble = value; SaveSettings(); ShowTab(activeTab); });
		nextRow++;
		AddNoteInRect(new UiRect(form.Label(nextRow).x, form.RowY(nextRow), SettingsRight() - form.Label(nextRow).x, ControlHeight), "当前使用：" + providerNames[Math.Max(0, Math.Min(providerIndex, providerNames.Length - 1))] + " / " + CurrentModels()[Math.Max(0, Math.Min(modelIndex, CurrentModels().Length - 1))]);
		AddDropdownOverlay(providerRect, providerNames, providerDropdownOpen, delegate(int value) { SetProvider(value); });
		AddDropdownOverlay(modelRect, CurrentModels(), modelDropdownOpen, delegate(int value) { modelIndex = value; SaveSettings(); modelDropdownOpen = false; ShowTab(activeTab); });
	}

	private void DrawTriggerPage()
	{
		DrawSettingsShell("触发");
		FormLayout form = NewForm();
		AddNumericStringStepper(form.Label(0), form.Control(0, 220f), "整轮结束冷却", cooldownSeconds, 0, 300, 1, delegate(string value) { cooldownSeconds = value; SaveSettings(); ShowTab(activeTab); });
		AddTextInRect(form.Label(1), "引用记忆", GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		AddButtonField(form.Control(1, 180f), "点击设置", ShowMemoryReferenceSettings);
		AddTextInRect(form.Label(2), "交流对象", GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		AddButtonField(form.Control(2, 180f), "点击设置", ShowCommunicationTargetSettings);
		AddTextInRect(form.Label(3), "对话轮数", GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		AddButtonField(form.Control(3, 180f), "点击设置", ShowDialogueRoundsSettings);
		AddTextInRect(form.Label(4), "对话字数", GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		AddButtonField(form.Control(4, 180f), "点击设置", ShowDialogueWordsSettings);
		AddTextInRect(form.Label(5), "总结字数", GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		AddButtonField(form.Control(5, 180f), "点击设置", ShowSummaryWordsSettings);
		AddTextInRect(form.Label(6), "事件气泡字数", GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		AddButtonField(form.Control(6, 180f), "点击设置", ShowCommandEventWordsSettings);
		AddNoteInRect(new UiRect(form.Label(7).x, form.RowY(7), SettingsRight() - form.Label(7).x, ControlHeight), "整轮对话播放完毕后，等待这里设置的秒数，再允许触发下一次日常对话。");
	}

	private void DrawPlaybackPage()
	{
		DrawSettingsShell("气泡");
		FormLayout form = NewForm();
		AddTextInRect(form.Label(0), "对话气泡", GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		AddButtonField(form.Control(0, 180f), "点击设置", ShowDialogueBubbleSettings);
	}

	private void DrawDisplayPage()
	{
		DrawSettingsShell("显示");
		FormLayout form = NewForm();
		AddDebugNumberField(form.Label(0), form.Control(0, 220f), "透明度", opacityPercent, 0, 80, 5, delegate(int value) { opacityPercent = value; ApplyDisplayChanges(); });
		AddNumericStringStepper(form.Label(1), form.Control(1, 220f), "字体大小", fontSizeValue, 0, 72, 1, delegate(string value) { fontSizeValue = value; ApplyDisplayChanges(); });
		AddDimensionStepper(form.Label(2), form.Control(2, 360f), "窗口宽度", windowWidthValue, (int)MinWindowWidth, 1800, delegate(string value) { windowWidthValue = value; ApplyDisplayChanges(); });
		AddDimensionStepper(form.Label(3), form.Control(3, 360f), "窗口高度", windowHeightValue, (int)MinWindowHeight, 1200, delegate(string value) { windowHeightValue = value; ApplyDisplayChanges(); });
		AddToggleField(form.Label(4), form.Control(4, 90f), "聊天自动滚动", autoScroll, delegate(bool value) { autoScroll = value; InvalidateChatLayoutFingerprint(); ShowTab(activeTab); });
		AddDebugNumberField(form.Label(5), form.Control(5, 220f), "表单行距", debugRowGap, 0, 80, 2, delegate(int value) { debugRowGap = value; ApplyDisplayChanges(); });
		AddDebugNumberField(form.Label(6), form.Control(6, 220f), "标签宽度", debugLabelWidth, 80, 260, 10, delegate(int value) { debugLabelWidth = value; ApplyDisplayChanges(); });
		AddDebugNumberField(form.Label(7), form.Control(7, 220f), "控件间距", debugControlGap, 0, 60, 2, delegate(int value) { debugControlGap = value; ApplyDisplayChanges(); });
		AddDebugNumberField(form.Label(8), form.Control(8, 220f), "两列间距", debugColumnGap, 0, 140, 10, delegate(int value) { debugColumnGap = value; ApplyDisplayChanges(); });
		AddDebugNumberField(form.Label(9), form.Control(9, 220f), "第二列偏移", debugSecondColumnOffset, -100, 200, 10, delegate(int value) { debugSecondColumnOffset = value; ApplyDisplayChanges(); });
		AddDebugNumberField(form.Label(10), form.Control(10, 220f), "设置左边距", debugSettingsLeft, 0, 80, 2, delegate(int value) { debugSettingsLeft = value; ApplyDisplayChanges(); });
		AddDebugNumberField(form.Label(11), form.Control(11, 220f), "聊天左右间距", debugChatSidePadding, 0, 120, 4, delegate(int value) { debugChatSidePadding = value; ApplyDisplayChanges(); });
		AddDebugNumberField(form.Label(12), form.Control(12, 220f), "聊天上下间距", debugChatVerticalPadding, 0, 40, 2, delegate(int value) { debugChatVerticalPadding = value; ApplyDisplayChanges(); });
		AddDebugNumberField(form.Label(13), form.Control(13, 220f), "聊天消息间距", debugChatInnerGap, -20, 40, 2, delegate(int value) { debugChatInnerGap = value; ApplyDisplayChanges(); });
		AddDebugNumberField(form.Label(14), form.Control(14, 220f), "聊天轮距", debugChatRoundGap, 0, 80, 2, delegate(int value) { debugChatRoundGap = value; ApplyDisplayChanges(); });
		AddDebugNumberField(form.Label(15), form.Control(15, 220f), "聊天保存轮数", maxChatRounds, 1, 50, 1, delegate(int value) { maxChatRounds = value; ApplyDisplayChanges(); });
		AddButtonField(form.Control(16, 180f), "恢复默认设置", delegate { ResetPreviewSettings(); ApplyDisplayChanges(); });
	}

	private void FillChatPreview()
	{
		if (chatList == null) return;
		if (!AICharacterMemoryDialogueRuntime.DebugModeSetting)
		{
			SyncIncrementalChatPreview();
			return;
		}
		SyncIncrementalChatPreview();
	}

	private void SyncIncrementalChatPreview()
	{
		SyncIncrementalChatPreview(null, null);
	}

	private void SyncIncrementalChatPreview(List<AICharacterMemoryDialogueRuntime.ChatRoundView> existingRounds, string existingLayoutFingerprint)
	{
		if (chatList == null) return;
		float perfStart = AICharacterMemoryDialogueRuntime.PerfTraceNowForUi();
		string layoutFingerprint = existingLayoutFingerprint ?? BuildChatLayoutFingerprint();
		float rowWidth = chatList.viewWidth > 0f ? chatList.viewWidth : chatList.width;
		bool layoutChanged = !string.Equals(layoutFingerprint, lastChatLayoutFingerprint, StringComparison.Ordinal);
		bool changed = layoutChanged;
		List<AICharacterMemoryDialogueRuntime.ChatRoundView> rounds = existingRounds ?? AICharacterMemoryDialogueRuntime.GetDebugWindowRoundViews();
		AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "ChatPreviewPrepare", perfStart, 8f, "rounds=" + (rounds == null ? 0 : rounds.Count).ToString(CultureInfo.InvariantCulture));
		perfStart = AICharacterMemoryDialogueRuntime.PerfTraceNowForUi();
		if (layoutChanged)
		{
			chatList.RemoveChildren(0, -1, true);
			renderedChatRounds.Clear();
			renderedChatStates.Clear();
			renderedChatFingerprints.Clear();
			renderedChatOrder.Clear();
		}
		AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "ChatPreviewClearOld", perfStart, 6f, "layoutChanged=" + layoutChanged.ToString());
		perfStart = AICharacterMemoryDialogueRuntime.PerfTraceNowForUi();
		Dictionary<int, AICharacterMemoryDialogueRuntime.ChatRoundView> desired = new Dictionary<int, AICharacterMemoryDialogueRuntime.ChatRoundView>();
		List<int> desiredOrder = new List<int>();
		foreach (AICharacterMemoryDialogueRuntime.ChatRoundView round in rounds)
		{
			if (round == null || round.Lines == null || round.Lines.Length == 0)
			{
				continue;
			}
			desired[round.Id] = round;
			desiredOrder.Add(round.Id);
		}
		AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "ChatPreviewBuildDesired", perfStart, 6f, "rounds=" + desiredOrder.Count.ToString(CultureInfo.InvariantCulture));
		perfStart = AICharacterMemoryDialogueRuntime.PerfTraceNowForUi();
		for (int i = renderedChatOrder.Count - 1; i >= 0; i--)
		{
			int id = renderedChatOrder[i];
			if (!desired.ContainsKey(id))
			{
				GComponent oldRound;
				if (renderedChatRounds.TryGetValue(id, out oldRound) && oldRound != null && oldRound.parent == chatList)
				{
					chatList.RemoveChild(oldRound, true);
				}
				renderedChatRounds.Remove(id);
				renderedChatStates.Remove(id);
				renderedChatFingerprints.Remove(id);
				renderedChatOrder.RemoveAt(i);
				changed = true;
			}
		}
		AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "ChatPreviewRemoveMissing", perfStart, 6f, "rendered=" + renderedChatOrder.Count.ToString(CultureInfo.InvariantCulture));
		perfStart = AICharacterMemoryDialogueRuntime.PerfTraceNowForUi();
		int rebuiltRounds = 0;
		for (int i = 0; i < desiredOrder.Count; i++)
		{
			int id = desiredOrder[i];
			AICharacterMemoryDialogueRuntime.ChatRoundView round = desired[id];
			string fingerprint = BuildRoundFingerprint(round.Lines, rowWidth);
			GComponent component;
			bool exists = renderedChatRounds.TryGetValue(id, out component) && component != null && component.parent == chatList;
			string existingFingerprint;
			bool same = exists && renderedChatFingerprints.TryGetValue(id, out existingFingerprint) && string.Equals(existingFingerprint, fingerprint, StringComparison.Ordinal);
			if (!same)
			{
				ChatRoundRenderState state;
				bool synced = exists && renderedChatStates.TryGetValue(id, out state) && SyncChatRoundLines(state, round.Lines, rowWidth);
				if (!synced)
				{
					state = MakeChatRoundState(round.Lines, rowWidth);
					GComponent newRound = state.Round;
					if (exists && component.parent == chatList)
					{
						int childIndex = chatList.GetChildIndex(component);
						chatList.RemoveChild(component, true);
						chatList.AddChildAt(newRound, Math.Max(0, Math.Min(childIndex, chatList.numChildren)));
					}
					else
					{
						chatList.AddChild(newRound);
					}
					renderedChatRounds[id] = newRound;
					renderedChatStates[id] = state;
					rebuiltRounds++;
				}
				renderedChatFingerprints[id] = fingerprint;
				changed = true;
			}
		}
		AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "ChatPreviewDiff", perfStart, 8f, "changed=" + changed.ToString() + "; rebuilt=" + rebuiltRounds.ToString(CultureInfo.InvariantCulture));
		perfStart = AICharacterMemoryDialogueRuntime.PerfTraceNowForUi();
		if (ReorderRenderedChatRounds(desiredOrder))
		{
			changed = true;
		}
		AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "ChatPreviewReorder", perfStart, 6f, "rounds=" + desiredOrder.Count.ToString(CultureInfo.InvariantCulture));
		perfStart = AICharacterMemoryDialogueRuntime.PerfTraceNowForUi();
		renderedChatOrder.Clear();
		renderedChatOrder.AddRange(desiredOrder);
		lastChatFingerprint = BuildRoundViewsFingerprint(rounds);
		lastDebugVersion = AICharacterMemoryDialogueRuntime.DebugVersion;
		lastChatLayoutFingerprint = layoutFingerprint;
		AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "ChatPreviewStoreState", perfStart, 6f, "rounds=" + desiredOrder.Count.ToString(CultureInfo.InvariantCulture));
		perfStart = AICharacterMemoryDialogueRuntime.PerfTraceNowForUi();
		if (!changed)
		{
			return;
		}
		AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "ChatPreviewApply", perfStart, 8f, "rounds=" + desiredOrder.Count.ToString(CultureInfo.InvariantCulture));
		perfStart = AICharacterMemoryDialogueRuntime.PerfTraceNowForUi();
		chatList.SetBoundsChangedFlag();
		chatList.EnsureBoundsCorrect();
		NormalizeChatListGeometry();
		if (chatList.scrollPane != null)
		{
			chatList.scrollPane.UpdateScrollBarVisible();
			ApplyChatScrollBarAlpha();
			if (autoScroll) chatList.scrollPane.SetPercY(1f, false);
			else RestoreChatScrollPosition();
			ApplyChatScrollBarAlpha();
		}
		AICharacterMemoryDialogueRuntime.RecordPerfTraceForUi("ui", "ChatPreviewLayout", perfStart, 8f, "rounds=" + desiredOrder.Count.ToString(CultureInfo.InvariantCulture));
	}

	private bool ReorderRenderedChatRounds(List<int> desiredOrder)
	{
		if (chatList == null || desiredOrder == null)
		{
			return false;
		}
		bool changed = false;
		for (int i = 0; i < desiredOrder.Count; i++)
		{
			GComponent component;
			if (!renderedChatRounds.TryGetValue(desiredOrder[i], out component) || component == null || component.parent != chatList)
			{
				continue;
			}
			int current = chatList.GetChildIndex(component);
			if (current != i)
			{
				chatList.SetChildIndex(component, i);
				changed = true;
			}
		}
		return changed;
	}

	private static string BuildRoundFingerprint(string[] lines, float rowWidth)
	{
		StringBuilder builder = new StringBuilder(rowWidth.ToString("0", CultureInfo.InvariantCulture)).Append('|');
		if (lines != null)
		{
			for (int i = 0; i < lines.Length; i++)
			{
				builder.Append(lines[i] ?? "").Append('\n');
			}
		}
		return builder.ToString();
	}

	private string BuildIncrementalChatFingerprint(List<int> order)
	{
		StringBuilder builder = new StringBuilder();
		if (order != null)
		{
			for (int i = 0; i < order.Count; i++)
			{
				int id = order[i];
				string fingerprint;
				builder.Append(id.ToString(CultureInfo.InvariantCulture)).Append(':');
				if (renderedChatFingerprints.TryGetValue(id, out fingerprint))
				{
					builder.Append(fingerprint);
				}
				builder.Append('|');
			}
		}
		return builder.ToString();
	}

	private string BuildRoundViewsFingerprint(List<AICharacterMemoryDialogueRuntime.ChatRoundView> rounds)
	{
		StringBuilder builder = new StringBuilder();
		if (rounds != null)
		{
			for (int i = 0; i < rounds.Count; i++)
			{
				AICharacterMemoryDialogueRuntime.ChatRoundView round = rounds[i];
				if (round == null || round.Lines == null || round.Lines.Length == 0)
				{
					continue;
				}
				builder.Append(round.Id.ToString(CultureInfo.InvariantCulture)).Append(':');
				for (int lineIndex = 0; lineIndex < round.Lines.Length; lineIndex++)
				{
					builder.Append(round.Lines[lineIndex] ?? "").Append('\n');
				}
				builder.Append('|');
			}
		}
		return builder.ToString();
	}

	private string BuildChatFingerprint()
	{
		List<List<string>> rounds = AICharacterMemoryDialogueRuntime.GetDebugWindowRounds();
		StringBuilder builder = new StringBuilder(BuildChatLayoutFingerprint()).Append('|');
		if (rounds != null)
		{
			foreach (List<string> round in rounds)
			{
				if (round == null) continue;
				foreach (string line in round)
				{
					builder.Append(line ?? "").Append('\n');
				}
				builder.Append("\u001e\n");
			}
		}
		return builder.ToString();
	}

	private string BuildChatLayoutFingerprint()
	{
		if (!chatLayoutFingerprintDirty && !string.IsNullOrEmpty(cachedChatLayoutFingerprint))
		{
			return cachedChatLayoutFingerprint;
		}
		cachedChatLayoutFingerprint = CurrentWindowWidth().ToString("0", CultureInfo.InvariantCulture) + "|" +
			CurrentWindowHeight().ToString("0", CultureInfo.InvariantCulture) + "|" +
			GetBodyFontSize().ToString(CultureInfo.InvariantCulture) + "|" +
			debugChatSidePadding.ToString(CultureInfo.InvariantCulture) + "|" +
			debugChatVerticalPadding.ToString(CultureInfo.InvariantCulture) + "|" +
			debugChatInnerGap.ToString(CultureInfo.InvariantCulture) + "|" +
			debugChatRoundGap.ToString(CultureInfo.InvariantCulture) + "|" +
			autoScroll.ToString();
		chatLayoutFingerprintDirty = false;
		return cachedChatLayoutFingerprint;
	}

	private void InvalidateChatLayoutFingerprint()
	{
		chatLayoutFingerprintDirty = true;
	}

	private GComponent MakeChatRound(string[] messages, float rowWidth)
	{
		return MakeChatRoundState(messages, rowWidth).Round;
	}

	private ChatRoundRenderState MakeChatRoundState(string[] messages, float rowWidth)
	{
		float sidePadding = Math.Max(0f, debugChatSidePadding);
		float verticalPadding = Math.Max(0f, debugChatVerticalPadding);
		float frameWidth = Math.Max(120f, rowWidth - sidePadding);
		float textGroupWidth = Math.Max(80f, frameWidth);
		ChatRoundRenderState state = new ChatRoundRenderState();
		GComponent tree = MakeTreeText(messages, textGroupWidth, state);
		float roundGap = Math.Max(0f, debugChatRoundGap);
		float height = tree.height + verticalPadding * 2f + roundGap;
		GComponent round = new GComponent();
		round.SetSize(rowWidth, height);
		GGraph frame = new GGraph();
		frame.DrawRect(frameWidth, Math.Max(12f, height - roundGap), 1, new Color(0.55f, 0.47f, 0.33f, WindowAlpha()), new Color(0.06f, 0.052f, 0.045f, WindowAlpha() * 0.70f));
		frame.SetXY((rowWidth - frameWidth) * 0.5f, 0f);
		frame.touchable = false;
		round.AddChild(frame);
		tree.SetXY(frame.x, Math.Max(0f, (height - roundGap - tree.height) * 0.5f));
		round.AddChild(tree);
		state.Round = round;
		state.Frame = frame;
		state.TextTree = tree;
		state.TextWidth = textGroupWidth;
		return state;
	}

	private GComponent MakeTreeText(string[] messages, float width)
	{
		return MakeTreeText(messages, width, null);
	}

	private GComponent MakeTreeText(string[] messages, float width, ChatRoundRenderState state)
	{
		int fontSize = GetBodyFontSize();
		GComponent item = new GComponent();
		float textWidth = Math.Max(80f, width);
		float y = 0f;
		int count = messages == null ? 0 : messages.Length;
		for (int i = 0; i < count; i++)
		{
			string msg = messages[i] ?? "";
			GTextField field = NewBodyText(msg, fontSize, Color.white);
			field.SetXY(0f, 0f);
			field.SetSize(textWidth, 10f);
			field.autoSize = AutoSizeType.Height;
			field.singleLine = false;
			field.verticalAlign = VertAlignType.Top;
			float height = Math.Max(fontSize + 6f, field.height);

			GComponent row = new GComponent();
			row.SetXY(0f, y);
			row.SetSize(textWidth, height);
			field.SetSize(textWidth, height);
			row.AddChild(field);
			item.AddChild(row);
			if (state != null)
			{
				state.Rows.Add(row);
				state.TextFields.Add(field);
			}
			y += height + debugChatInnerGap;
		}
		float contentHeight = count > 0 ? y - debugChatInnerGap : 0f;
		item.SetSize(width, Math.Max(12f, contentHeight));
		return item;
	}

	private bool SyncChatRoundLines(ChatRoundRenderState state, string[] messages, float rowWidth)
	{
		if (state == null || state.Round == null || state.Frame == null || state.TextTree == null)
		{
			return false;
		}
		int fontSize = GetBodyFontSize();
		int desiredCount = messages == null ? 0 : messages.Length;
		float sidePadding = Math.Max(0f, debugChatSidePadding);
		float verticalPadding = Math.Max(0f, debugChatVerticalPadding);
		float frameWidth = Math.Max(120f, rowWidth - sidePadding);
		float textWidth = Math.Max(80f, frameWidth);
		float y = 0f;
		for (int i = 0; i < desiredCount; i++)
		{
			string msg = messages[i] ?? "";
			GComponent row;
			GTextField field;
			if (i < state.TextFields.Count)
			{
				row = state.Rows[i];
				field = state.TextFields[i];
				if (!string.Equals(field.text, msg, StringComparison.Ordinal))
				{
					field.text = msg;
				}
			}
			else
			{
				field = NewBodyText(msg, fontSize, Color.white);
				field.autoSize = AutoSizeType.Height;
				field.singleLine = false;
				field.verticalAlign = VertAlignType.Top;
				row = new GComponent();
				row.AddChild(field);
				state.TextTree.AddChild(row);
				state.Rows.Add(row);
				state.TextFields.Add(field);
			}
			field.SetXY(0f, 0f);
			field.SetSize(textWidth, 10f);
			float height = Math.Max(fontSize + 6f, field.height);
			row.SetXY(0f, y);
			row.SetSize(textWidth, height);
			field.SetSize(textWidth, height);
			y += height + debugChatInnerGap;
		}
		for (int i = state.Rows.Count - 1; i >= desiredCount; i--)
		{
			GComponent row = state.Rows[i];
			if (row != null && row.parent == state.TextTree)
			{
				state.TextTree.RemoveChild(row, true);
			}
			state.Rows.RemoveAt(i);
			state.TextFields.RemoveAt(i);
		}
		float contentHeight = desiredCount > 0 ? y - debugChatInnerGap : 0f;
		state.TextTree.SetSize(textWidth, Math.Max(12f, contentHeight));
		float roundGap = Math.Max(0f, debugChatRoundGap);
		float heightTotal = state.TextTree.height + verticalPadding * 2f + roundGap;
		state.Round.SetSize(rowWidth, heightTotal);
		state.Frame.SetSize(frameWidth, Math.Max(12f, heightTotal - roundGap));
		state.Frame.SetXY((rowWidth - frameWidth) * 0.5f, 0f);
		state.TextTree.SetXY(state.Frame.x, Math.Max(0f, (heightTotal - roundGap - state.TextTree.height) * 0.5f));
		state.TextWidth = textWidth;
		return true;
	}

	private static int TextUnits(string text)
	{
		int units = 0;
		string raw = text ?? "";
		for (int i = 0; i < raw.Length; i++) units += raw[i] <= '\u007f' ? 1 : 2;
		return units;
	}

	private void NormalizeChatListGeometry()
	{
		if (chatList == null || chatBox == null) return;
		chatList.SetXY(0f, 0f);
		chatList.SetSize(chatBox.width, chatBox.height);
		chatList.viewWidth = chatBox.width;
		chatList.viewHeight = chatBox.height;
		ApplyChatScrollBarAlpha();
	}

	private void ApplyChatScrollBarAlpha()
	{
		if (activeTab != 0 || chatList == null) return;
		ApplyScrollBarAlphaRecursive(chatList, WindowAlpha(), false);
	}

	private void ApplyScrollBarAlphaRecursive(GObject obj, float alpha, bool insideScrollBar)
	{
		if (obj == null) return;
		string name = obj.name ?? "";
		bool isScrollPart = name.IndexOf("scroll", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("bar", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("grip", StringComparison.OrdinalIgnoreCase) >= 0;
		bool inScrollTree = insideScrollBar || isScrollPart;
		if (isScrollPart)
		{
			obj.alpha = alpha;
		}
		if (inScrollTree && obj.width > 0f && obj.width <= 30f && obj.height > 0f && obj.height < MinChatScrollGripSize)
		{
			obj.SetSize(obj.width, MinChatScrollGripSize);
		}
		GComponent component = obj as GComponent;
		if (component == null) return;
		for (int i = 0; i < component.numChildren; i++)
		{
			ApplyScrollBarAlphaRecursive(component.GetChildAt(i), alpha, inScrollTree);
		}
	}

	private void DrawSettingsShell(string caption)
	{
		settingsList = CreateList(ContentX, ContentY + 4f, CurrentContentWidth(), Math.Max(20f, CurrentContentHeight() - 8f));
		AddPageToPanel(settingsList);
		ConfigureListScroll(settingsList);
		settingsContent = new GComponent();
		settingsContent.SetSize(settingsList.viewWidth, settingsList.viewHeight);
		settingsList.AddChild(settingsContent);
		settingsList.SetBoundsChangedFlag();
		settingsList.EnsureBoundsCorrect();
		UpdateSettingsScrollAbility();
	}

	private FormLayout NewForm()
	{
		float x = SettingsFormX();
		float right = SettingsRight();
		float usable = Math.Max(220f, right - x);
		float columnGap = usable < 640f ? Math.Min(debugColumnGap, 20f) : debugColumnGap;
		float columnWidth = Math.Max(120f, (usable - columnGap) * 0.5f);
		return new FormLayout(x, SettingsFormTop(), ControlHeight, debugRowGap, debugLabelWidth, debugControlGap, columnGap, columnWidth, right);
	}

	private float SettingsFormX()
	{
		return settingsContent != null ? debugSettingsLeft : 0f;
	}

	private float SettingsFormTop()
	{
		return 4f;
	}

	private float SettingsRight()
	{
		if (settingsContent != null) return Math.Max(260f, settingsContent.width - 12f);
		if (settingsList != null) return Math.Max(260f, settingsList.viewWidth - 24f);
		return ContentX + CurrentContentWidth() - 24f;
	}

	private void AddTextInRect(UiRect rect, string text, int size, Color color, VertAlignType verticalAlign)
	{
		GTextField label = NewText(text, size, color);
		label.SetXY(rect.x, rect.y);
		label.SetSize(rect.w, rect.h);
		label.autoSize = AutoSizeType.None;
		label.align = AlignType.Center;
		label.verticalAlign = verticalAlign;
		AddPage(label);
	}

	private void AddNoteInRect(UiRect rect, string text)
	{
		if (rect.w <= 20f) return;
		GTextField label = NewText(text, Math.Max(12, GetUiFontSize() - 1), new Color(0.92f, 0.9f, 0.84f, 1f));
		label.SetXY(rect.x, rect.y);
		label.SetSize(rect.w, rect.h);
		label.autoSize = AutoSizeType.None;
		label.align = AlignType.Left;
		label.verticalAlign = VertAlignType.Middle;
		AddPage(label);
	}

	private UiRect InlineNoteRect(UiRect controlRect, int value)
	{
		float x = controlRect.x + CompactStepperWidth(value, controlRect.w) + 12f;
		float w = SettingsRight() - x;
		return new UiRect(x, controlRect.y, Math.Max(0f, w), controlRect.h);
	}

	private float CompactStepperWidth(int value, float width)
	{
		float buttonW = Math.Min(38f, Math.Max(28f, width * 0.16f));
		float gap = 6f;
		float valueW = Math.Min(Math.Max(44f, EstimateTextWidth(value.ToString(), GetUiFontSize()) + 24f), Math.Max(44f, width - buttonW * 2f - gap * 2f));
		return valueW + gap + buttonW + gap + buttonW;
	}

	private void AddDropdownField(UiRect rect, string label, string[] choices, int selected, bool open, EventCallback0 onToggle)
	{
		AddTextInRect(new UiRect(rect.x, rect.y, rect.w, ControlHeight), label, GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		string shown = (selected >= 0 && selected < choices.Length) ? choices[selected] : "";
		AddPage(NewButton(shown + (open ? "  ^" : "  v"), rect.x, rect.y + ControlHeight, rect.w, ControlHeight, onToggle));
	}

	private void AddDropdownOverlay(UiRect rect, string[] choices, bool open, Action<int> onSelect)
	{
		if (!open) return;
		for (int i = 0; i < choices.Length; i++)
		{
			int option = i;
			AddPage(NewButton(choices[i], rect.x, rect.y + ControlHeight * 2f + i * ControlHeight, rect.w, ControlHeight, delegate { if (onSelect != null) onSelect(option); }));
		}
	}

	private void AddInputField(UiRect labelRect, UiRect inputRect, string label, string value, bool password, Action<string> onChanged)
	{
		AddInputFieldCore(labelRect, inputRect, label, value, password, onChanged, false);
	}

	private void AddCommitInputField(UiRect labelRect, UiRect inputRect, string label, string value, bool password, Action<string> onCommitted)
	{
		AddInputFieldCore(labelRect, inputRect, label, value, password, onCommitted, true);
	}

	private void AddInputFieldCore(UiRect labelRect, UiRect inputRect, string label, string value, bool password, Action<string> onChanged, bool commitOnly)
	{
		AddTextInRect(labelRect, label, GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		string shown = password ? (string.IsNullOrEmpty(value) ? "未输入" : "已输入") : (value ?? "");
		if (string.IsNullOrEmpty(shown)) shown = password ? "点击填写密钥" : "点击填写";
		float width = Math.Min(inputRect.w, Math.Max(82f, EstimateTextWidth(shown, Math.Max(12, GetUiFontSize() - 2)) + 30f));
		AddPage(NewValueButton(shown, inputRect.x, inputRect.y, width, inputRect.h, delegate { OpenInputOverlay(label, value, password, onChanged); }));
	}

	private void AddToggleField(UiRect labelRect, UiRect buttonRect, string label, bool value, Action<bool> onChanged)
	{
		AddTextInRect(labelRect, label, GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		AddPage(NewButton(value ? "ON" : "OFF", buttonRect.x, buttonRect.y, buttonRect.w, buttonRect.h, delegate { if (onChanged != null) onChanged(!value); }));
	}

	private void OpenInputOverlay(string label, string value, bool password, Action<string> onCommitted)
	{
		CloseInputOverlay();
		SaveActiveScrollPosition();
		float width = Math.Min(520f, Math.Max(300f, CurrentWindowWidth() - 48f));
		float height = 156f;
		float x = Math.Max(12f, (panel.width - width) * 0.5f);
		float y = Math.Max(52f, (panel.height - height) * 0.5f);
		inputOverlay = new GComponent();
		inputOverlay.SetXY(x, y);
		inputOverlay.SetSize(width, height);
		inputOverlay.touchable = true;

		GGraph bg = new GGraph();
		bg.DrawRect(width, height, 1, new Color(0.72f, 0.62f, 0.42f, WindowAlpha()), new Color(0.05f, 0.045f, 0.038f, WindowAlpha()));
		bg.SetSize(width, height);
		bg.touchable = true;
		inputOverlay.AddChild(bg);

		GTextField title = NewText(label, Math.Max(GetUiFontSize(), 16), new Color(0.96f, 0.86f, 0.62f, 1f));
		title.SetXY(16f, 12f);
		title.SetSize(width - 32f, 28f);
		inputOverlay.AddChild(title);

		GTextInput input = new GTextInput();
		input.SetXY(18f, 52f);
		input.SetSize(width - 36f, 36f);
		input.text = value ?? "";
		input.fontsize = Math.Max(12, GetUiFontSize());
		input.color = new Color(0.96f, 0.92f, 0.82f, 1f);
		input.promptText = password ? "enter api key" : "enter value";
		input.displayAsPassword = password;
		input.singleLine = true;
		input.touchable = true;
		inputOverlay.AddChild(input);
		bool committed = false;
		Action commit = delegate
		{
			if (committed || inputOverlay == null) return;
			committed = true;
			string text = input.text;
			CloseInputOverlay();
			if (onCommitted != null) onCommitted(text);
			RestoreActiveScrollPosition();
		};

		inputOverlay.AddChild(NewButton("确定", 18f, 108f, 96f, 32f, delegate
		{
			if (inputOverlay == null) return;
			commit();
		}));
		inputOverlay.AddChild(NewButton("取消", 126f, 108f, 96f, 32f, delegate
		{
			CloseInputOverlay();
			RestoreActiveScrollPosition();
		}));
		input.onSubmit.Add((EventCallback0)delegate
		{
			if (inputOverlay == null) return;
			commit();
		});

		panel.AddChild(inputOverlay);
	}

	private void OpenMultilineInputOverlay(string label, string value, Action<string> onCommitted)
	{
		CloseInputOverlay();
		SaveActiveScrollPosition();
		float width = Math.Min(760f, Math.Max(420f, CurrentWindowWidth() - 48f));
		float height = Math.Min(520f, Math.Max(320f, CurrentWindowHeight() - 74f));
		float x = Math.Max(12f, (panel.width - width) * 0.5f);
		float y = Math.Max(52f, (panel.height - height) * 0.5f);
		inputOverlay = new GComponent();
		inputOverlay.SetXY(x, y);
		inputOverlay.SetSize(width, height);
		inputOverlay.touchable = true;

		GGraph bg = new GGraph();
		bg.DrawRect(width, height, 1, new Color(0.72f, 0.62f, 0.42f, WindowAlpha()), new Color(0.05f, 0.045f, 0.038f, WindowAlpha()));
		bg.SetSize(width, height);
		bg.touchable = true;
		inputOverlay.AddChild(bg);

		GTextField title = NewText(label, Math.Max(GetUiFontSize(), 16), new Color(0.96f, 0.86f, 0.62f, 1f));
		title.SetXY(16f, 12f);
		title.SetSize(width - 32f, 30f);
		title.align = AlignType.Center;
		inputOverlay.AddChild(title);

		GTextInput input = new GTextInput();
		input.SetXY(18f, 54f);
		input.SetSize(width - 36f, height - 112f);
		input.text = value ?? "";
		input.fontsize = Math.Max(12, GetUiFontSize());
		input.color = new Color(0.96f, 0.92f, 0.82f, 1f);
		input.promptText = "输入会追加到每次发给 AI 的提示词最上方";
		input.displayAsPassword = false;
		input.singleLine = false;
		input.touchable = true;
		inputOverlay.AddChild(input);

		inputOverlay.AddChild(NewButton("确定", 18f, height - 44f, 96f, 32f, delegate
		{
			if (inputOverlay == null) return;
			string text = input.text ?? "";
			CloseInputOverlay();
			if (onCommitted != null) onCommitted(text);
			RestoreActiveScrollPosition();
		}));
		inputOverlay.AddChild(NewButton("取消", 126f, height - 44f, 96f, 32f, delegate
		{
			CloseInputOverlay();
			RestoreActiveScrollPosition();
		}));
		panel.AddChild(inputOverlay);
	}

	private void ShowMemoryReferenceSettings()
	{
		ShowSettingsOverlay("引用记忆", 2, delegate(float leftX, float rowY, float labelW, float controlX, float controlW, float rowGap)
		{
			AddOverlayWeightRow("引用概率", memoryChance, leftX, rowY, labelW, controlX, controlW, 0, 100, 5, delegate(int value) { memoryChance = value; SaveSettings(); });
			AddOverlayWeightRow("引用数量", memoryQuoteCount, leftX, rowY + rowGap, labelW, controlX, controlW, 0, 10, 1, delegate(int value) { memoryQuoteCount = value; SaveSettings(); });
		}, "引用概率决定生成对话时是否参考旧记忆。\n引用数量表示最多带几条记忆给 AI。");
	}

	private void ShowCommunicationTargetSettings()
	{
		ShowSettingsOverlay("交流对象", 3, delegate(float leftX, float rowY, float labelW, float controlX, float controlW, float rowGap)
		{
			AddOverlayWeightRow("自言自语概率", monologueWeight, leftX, rowY, labelW, controlX, controlW, 0, 100, 5, delegate(int value) { SetCommunicationWeights(value); SaveSettings(); ShowTab(activeTab); });
			AddOverlayWeightRow("角色交流概率", companionTalkWeight, leftX, rowY + rowGap, labelW, controlX, controlW, 0, 100, 5, delegate(int value) { SetCommunicationWeights(100 - value); SaveSettings(); ShowTab(activeTab); });
			AddOverlayStringStepperRow("对话距离", nearbyRange, leftX, rowY + rowGap * 2f, labelW, controlX, controlW, 0, 50, 1, delegate(string value) { nearbyRange = value; SaveSettings(); });
		},
			"两个概率相加固定为 100。\n" +
			"改其中一个，另一个会自动调整。\n" +
			"附近没有可交流角色时，会改为自言自语。");
	}

	private void ShowUserPromptPrefixSettings()
	{
		OpenMultilineInputOverlay("提示词系统", userPromptPrefix, delegate(string value)
		{
			userPromptPrefix = value ?? "";
			SaveSettings();
			ShowTab(activeTab);
		});
	}

	private void ShowDialogueRoundsSettings()
	{
		ShowSettingsOverlay("对话轮数", 2, delegate(float leftX, float rowY, float labelW, float controlX, float controlW, float rowGap)
		{
			AddOverlayWeightRow("最大轮数", maxRounds, leftX, rowY, labelW, controlX, controlW, 1, 8, 1, delegate(int value) { maxRounds = value; if (minRounds > maxRounds) minRounds = maxRounds; SaveSettings(); ShowDialogueRoundsSettings(); });
			AddOverlayWeightRow("最小轮数", minRounds, leftX, rowY + rowGap, labelW, controlX, controlW, 1, 8, 1, delegate(int value) { minRounds = value; if (maxRounds < minRounds) maxRounds = minRounds; SaveSettings(); ShowDialogueRoundsSettings(); });
		}, "实际对话轮数会在最小和最大之间随机。\n一轮通常是甲说一句，乙回一句。");
	}

	private void ShowDialogueWordsSettings()
	{
		ShowSettingsOverlay("对话字数", 2, delegate(float leftX, float rowY, float labelW, float controlX, float controlW, float rowGap)
		{
			AddOverlayWeightRow("最大字数", maxDialogueWords, leftX, rowY, labelW, controlX, controlW, 5, 120, 5, delegate(int value) { maxDialogueWords = value; if (minDialogueWords > maxDialogueWords) minDialogueWords = maxDialogueWords; SaveSettings(); ShowDialogueWordsSettings(); });
			AddOverlayWeightRow("最小字数", minDialogueWords, leftX, rowY + rowGap, labelW, controlX, controlW, 5, 120, 5, delegate(int value) { minDialogueWords = value; if (maxDialogueWords < minDialogueWords) maxDialogueWords = minDialogueWords; SaveSettings(); ShowDialogueWordsSettings(); });
		}, "控制每句对话的建议字数范围。\n数值会写入提示词，AI 仍可能略有浮动。");
	}

	private void ShowSummaryWordsSettings()
	{
		ShowSettingsOverlay("总结字数", 2, delegate(float leftX, float rowY, float labelW, float controlX, float controlW, float rowGap)
		{
			AddOverlayWeightRow("最大字数", maxSummaryWords, leftX, rowY, labelW, controlX, controlW, 10, 160, 5, delegate(int value) { maxSummaryWords = value; if (minSummaryWords > maxSummaryWords) minSummaryWords = maxSummaryWords; SaveSettings(); ShowSummaryWordsSettings(); });
			AddOverlayWeightRow("最小字数", minSummaryWords, leftX, rowY + rowGap, labelW, controlX, controlW, 10, 160, 5, delegate(int value) { minSummaryWords = value; if (maxSummaryWords < minSummaryWords) maxSummaryWords = minSummaryWords; SaveSettings(); ShowSummaryWordsSettings(); });
		}, "控制写入角色印象记忆的总结字数范围。\n只在本次对话需要写总结记忆时生效。");
	}

	private void ShowCommandEventWordsSettings()
	{
		ShowSettingsOverlay("事件气泡字数", 1, delegate(float leftX, float rowY, float labelW, float controlX, float controlW, float rowGap)
		{
			AddOverlayWeightRow("建议字数", commandEventWords, leftX, rowY, labelW, controlX, controlW, 5, 80, 5, delegate(int value) { commandEventWords = value; SaveSettings(); ShowCommandEventWordsSettings(); });
		}, "控制攻击、装备、食用等事件气泡的建议字数。\n数值会写入提示词，AI 仍可能略有浮动。");
	}

	private void ShowDialogueBubbleSettings()
	{
		ShowSettingsOverlay("对话气泡", 3, delegate(float leftX, float rowY, float labelW, float controlX, float controlW, float rowGap)
		{
			AddOverlayStringStepperRow("气泡显示时间", bubbleDisplaySeconds, leftX, rowY, labelW, controlX, controlW, 1, 30, 1, delegate(string value) { bubbleDisplaySeconds = value; SaveSettings(); });
			AddOverlayStringStepperRow("气泡间隔", replyBubbleGap, leftX, rowY + rowGap, labelW, controlX, controlW, 0, 30, 1, delegate(string value) { replyBubbleGap = value; SaveSettings(); });
			AddOverlayStringStepperRow("轮次间隔", dialogueGap, leftX, rowY + rowGap * 2f, labelW, controlX, controlW, 0, 60, 1, delegate(string value) { dialogueGap = value; SaveSettings(); });
		}, "气泡显示时间控制单条气泡保留多久。\n气泡间隔控制双方前后开口的间隔。\n轮次间隔控制一轮结束后多久进入下一轮。");
	}

	private void ShowSettingsOverlay(string titleText, int rowCount, OverlayRowsDrawer drawRows, string noteText)
	{
		CloseInputOverlay();
		SaveActiveScrollPosition();
		float width = Math.Min(760f, Math.Max(420f, CurrentWindowWidth() - 48f));
		float height = Math.Min(420f, Math.Max(300f, CurrentWindowHeight() - 74f));
		float x = Math.Max(12f, Math.Min(panel.width - width - 12f, SettingsFormX()));
		float y = Math.Max(52f, Math.Min(panel.height - height - 12f, ContentY + 4f + SettingsFormTop() + (ControlHeight + debugRowGap) * 3f));
		inputOverlay = new GComponent();
		inputOverlay.SetXY(x, y);
		inputOverlay.SetSize(width, height);
		inputOverlay.touchable = true;

		GGraph bg = new GGraph();
		float overlayAlpha = Math.Max(0.88f, WindowAlpha());
		bg.DrawRect(width, height, 1, new Color(0.72f, 0.62f, 0.42f, overlayAlpha), new Color(0.05f, 0.045f, 0.038f, overlayAlpha));
		bg.SetSize(width, height);
		bg.touchable = true;
		inputOverlay.AddChild(bg);

		GTextField title = NewText(titleText, Math.Max(GetUiFontSize(), 16), new Color(0.96f, 0.86f, 0.62f, 1f));
		title.SetXY(16f, 12f);
		title.SetSize(width - 32f, 30f);
		title.autoSize = AutoSizeType.None;
		title.align = AlignType.Center;
		title.verticalAlign = VertAlignType.Middle;
		inputOverlay.AddChild(title);

		float leftX = 22f;
		float labelW = Math.Min(Math.Max(120f, debugLabelWidth), Math.Max(120f, width * 0.34f));
		float controlX = leftX + labelW + Math.Max(0f, debugControlGap) + 10f;
		float controlW = Math.Min(240f, Math.Max(150f, width - controlX - 22f));
		float rowY = 58f;
		float rowGap = ControlHeight + Math.Max(4f, debugRowGap);
		if (drawRows != null) drawRows(leftX, rowY, labelW, controlX, controlW, rowGap);

		float noteY = rowY + rowGap * Math.Max(0, rowCount) + Math.Max(8f, debugRowGap);
		float noteH = Math.Max(70f, height - noteY - 58f);
		AddOverlayScrollableNote(noteText ?? "", 22f, noteY, width - 44f, noteH);

		inputOverlay.AddChild(NewButton("关闭", (width - 108f) * 0.5f, height - 44f, 108f, 32f, delegate
		{
			CloseInputOverlay();
			RestoreActiveScrollPosition();
		}));
		panel.AddChild(inputOverlay);
	}

	private void AddOverlayWeightRow(string label, int value, float labelX, float y, float labelW, float controlX, float controlW, int min, int max, int step, Action<int> onChanged)
	{
		GTextField labelText = NewText(label, GetUiFontSize(), MutedTextColor());
		labelText.SetXY(labelX, y);
		labelText.SetSize(labelW, ControlHeight);
		labelText.autoSize = AutoSizeType.None;
		labelText.align = AlignType.Center;
		labelText.verticalAlign = VertAlignType.Middle;
		inputOverlay.AddChild(labelText);
		AddStepperObjects(inputOverlay, controlX, y, controlW, ControlHeight, value, min, max, step, onChanged);
	}

	private void AddOverlayStringStepperRow(string label, string value, float labelX, float y, float labelW, float controlX, float controlW, int min, int max, int step, Action<string> onChanged)
	{
		int parsed = ParseIntClamped(value, min, min, max);
		AddOverlayWeightRow(label, parsed, labelX, y, labelW, controlX, controlW, min, max, step, delegate(int next)
		{
			if (onChanged != null) onChanged(next.ToString(CultureInfo.InvariantCulture));
		});
	}

	private void AddOverlayScrollableNote(string text, float x, float y, float width, float height)
	{
		GList list = CreateList(x, y, width, height);
		list.lineGap = 0;
		inputOverlay.AddChild(list);
		ConfigureListScroll(list);

		GTextField body = NewText(text, Math.Max(12, GetUiFontSize()), new Color(0.94f, 0.91f, 0.82f, 1f));
		body.SetXY(0f, 0f);
		body.SetSize(Math.Max(60f, width - 18f), 10f);
		body.autoSize = AutoSizeType.Height;
		body.singleLine = false;
		body.align = AlignType.Left;
		body.verticalAlign = VertAlignType.Top;
		GComponent item = new GComponent();
		item.SetSize(width, Math.Max(height, body.height + 8f));
		item.AddChild(body);
		list.AddChild(item);
		list.SetBoundsChangedFlag();
		list.EnsureBoundsCorrect();
		if (list.scrollPane != null)
		{
			list.scrollPane.UpdateScrollBarVisible();
			list.scrollPane.SetPercY(0f, false);
		}
	}

	private void CloseInputOverlay()
	{
		if (inputOverlay != null && inputOverlay.parent != null)
		{
			inputOverlay.parent.RemoveChild(inputOverlay, true);
		}
		inputOverlay = null;
	}

	private void AddReadonlyField(UiRect labelRect, UiRect valueRect, string label, string value)
	{
		AddTextInRect(labelRect, label, GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		AddTextInRect(valueRect, value, GetUiFontSize(), new Color(0.92f, 0.9f, 0.84f, 1f), VertAlignType.Middle);
	}

	private void AddButtonField(UiRect buttonRect, string label, EventCallback0 callback)
	{
		float w = Math.Min(buttonRect.w, Math.Max(80f, EstimateTextWidth(label, Math.Max(12, GetUiFontSize() - 2)) + 28f));
		AddPage(NewButton(label, buttonRect.x, buttonRect.y, w, buttonRect.h, callback));
	}

	private void AddNumberField(UiRect labelRect, UiRect controlRect, string label, int value, int min, int max, Action<int> onChanged)
	{
		AddDebugNumberField(labelRect, controlRect, label, value, min, max, 1, onChanged);
	}

	private void AddNumericStringStepper(UiRect labelRect, UiRect controlRect, string label, string value, int min, int max, int step, Action<string> onChanged)
	{
		int parsed = ParseIntClamped(value, min, min, max);
		AddDebugNumberField(labelRect, controlRect, label, parsed, min, max, step, delegate(int next)
		{
			if (onChanged != null) onChanged(next.ToString());
		});
	}

	private void AddDebugNumberField(UiRect labelRect, UiRect controlRect, string label, int value, int min, int max, int step, Action<int> onChanged)
	{
		AddTextInRect(labelRect, label, GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		AddStepperObjects(null, controlRect.x, controlRect.y, controlRect.w, controlRect.h, value, min, max, step, onChanged);
	}

	private void AddDimensionStepper(UiRect labelRect, UiRect controlRect, string label, string value, int min, int max, Action<string> onChanged)
	{
		AddTextInRect(labelRect, label, GetUiFontSize(), MutedTextColor(), VertAlignType.Middle);
		int current = ParseIntClamped(value, min, min, max);
		float buttonW = Math.Min(44f, Math.Max(34f, controlRect.w * 0.13f));
		float gap = 5f;
		float valueW = Math.Min(Math.Max(58f, EstimateTextWidth(current.ToString(), GetUiFontSize()) + 24f), Math.Max(48f, controlRect.w - buttonW * 4f - gap * 4f));
		GTextField valueText = NewText(current.ToString(), GetUiFontSize(), new Color(0.92f, 0.9f, 0.84f, 1f));
		valueText.SetXY(controlRect.x, controlRect.y);
		valueText.SetSize(valueW, controlRect.h);
		AddPage(valueText);
		float x = controlRect.x + valueW + gap;
		AddDimensionButton("-100", x, controlRect.y, buttonW, controlRect.h, -100, current, min, max, valueText, onChanged);
		x += buttonW + gap;
		AddDimensionButton("-10", x, controlRect.y, buttonW, controlRect.h, -10, current, min, max, valueText, onChanged);
		x += buttonW + gap;
		AddDimensionButton("+10", x, controlRect.y, buttonW, controlRect.h, 10, current, min, max, valueText, onChanged);
		x += buttonW + gap;
		AddDimensionButton("+100", x, controlRect.y, buttonW, controlRect.h, 100, current, min, max, valueText, onChanged);
	}

	private void AddDimensionButton(string text, float x, float y, float w, float h, int delta, int startValue, int min, int max, GTextField valueText, Action<string> onChanged)
	{
		int current = startValue;
		AddPage(NewRepeatButton(text, x, y, w, h, delegate
		{
			current = ParseIntClamped(valueText.text, startValue, min, max);
			current = Math.Max(min, Math.Min(max, current + delta));
			valueText.text = current.ToString();
			if (onChanged != null) onChanged(current.ToString());
			SaveSettings();
		}));
	}

	private void AddStepperObjects(GComponent parent, float x, float y, float w, float h, int value, int min, int max, int step, Action<int> onChanged)
	{
		int current = Math.Max(min, Math.Min(max, value));
		float buttonW = Math.Min(38f, Math.Max(28f, w * 0.16f));
		float gap = 6f;
		float valueW = Math.Min(Math.Max(44f, EstimateTextWidth(current.ToString(), GetUiFontSize()) + 24f), Math.Max(44f, w - buttonW * 2f - gap * 2f));
		GTextField valueText = NewText(current.ToString(), GetUiFontSize(), new Color(0.92f, 0.9f, 0.84f, 1f));
		valueText.SetXY(x, y);
		valueText.SetSize(valueW, h);
		AddToParentOrPage(parent, valueText);
		AddToParentOrPage(parent, NewRepeatButton("-", x + valueW + gap, y, buttonW, h, delegate
		{
			current = Math.Max(min, current - step);
			valueText.text = current.ToString();
			if (onChanged != null) onChanged(current);
			SaveSettings();
		}));
		AddToParentOrPage(parent, NewRepeatButton("+", x + valueW + gap + buttonW + gap, y, buttonW, h, delegate
		{
			current = Math.Min(max, current + step);
			valueText.text = current.ToString();
			if (onChanged != null) onChanged(current);
			SaveSettings();
		}));
	}

	private void AddToParentOrPage(GComponent parent, GObject obj)
	{
		if (parent != null) parent.AddChild(obj);
		else AddPage(obj);
	}

	private string[] CurrentModels()
	{
		int index = Math.Max(0, Math.Min(providerIndex, modelNames.Length - 1));
		return modelNames[index];
	}

	private string CurrentApiKey()
	{
		if (providerIndex == 1)
		{
			return AICharacterMemoryDialogueRuntime.MimoPlanApiKeySetting ?? "";
		}
		if (providerIndex == 2)
		{
			return AICharacterMemoryDialogueRuntime.MimoTokenApiKeySetting ?? "";
		}
		return AICharacterMemoryDialogueRuntime.DeepSeekApiKeySetting ?? "";
	}

	private void SetCurrentApiKey(string value)
	{
		if (providerIndex == 1)
		{
			AICharacterMemoryDialogueRuntime.MimoPlanApiKeySetting = value;
		}
		else if (providerIndex == 2)
		{
			AICharacterMemoryDialogueRuntime.MimoTokenApiKeySetting = value;
		}
		else
		{
			AICharacterMemoryDialogueRuntime.DeepSeekApiKeySetting = value;
		}
	}

	private static string ProviderValue(int index)
	{
		if (index == 1) return "MIMO_PLAN";
		if (index == 2) return "MIMO_TOKEN";
		return "DeepSeek";
	}

	private static int ProviderIndexFromValue(string value)
	{
		string compact = (value ?? "").Trim().Replace(" ", "").Replace("_", "").Replace("-", "").Replace("（", "(").Replace("）", ")").ToLowerInvariant();
		if (compact == "mimo(plan)" || compact == "mimoplan" || compact == "planmimo") return 1;
		if (compact == "mimo(token)" || compact == "mimotoken" || compact == "tokenmimo") return 2;
		return 0;
	}

	private int ModelIndexFromValue(int provider)
	{
		string value = AICharacterMemoryDialogueRuntime.DeepSeekModelSetting;
		if (provider == 1) value = AICharacterMemoryDialogueRuntime.MimoPlanModelSetting;
		else if (provider == 2) value = AICharacterMemoryDialogueRuntime.MimoTokenModelSetting;
		string[] models = modelNames[Math.Max(0, Math.Min(provider, modelNames.Length - 1))];
		for (int i = 0; i < models.Length; i++)
		{
			if (string.Equals(ModelValue(models[i]), value, StringComparison.OrdinalIgnoreCase))
			{
				return i;
			}
		}
		return 0;
	}

	private string ModelValue(string displayName)
	{
		if (providerIndex == 1 || providerIndex == 2)
		{
			if (string.Equals(displayName, "MIMO-V2.5", StringComparison.OrdinalIgnoreCase) || string.Equals(displayName, "mimo-v2.5", StringComparison.OrdinalIgnoreCase))
			{
				return "mimo-v2.5";
			}
			return "mimo-v2.5-pro";
		}
		if (string.Equals(displayName, "DeepSeek-V4-Pro", StringComparison.OrdinalIgnoreCase) || string.Equals(displayName, "deepseek-v4-pro", StringComparison.OrdinalIgnoreCase))
		{
			return "deepseek-v4-pro";
		}
		return "deepseek-v4-flash";
	}

	private float AdaptiveChoiceWidth(string[] choices, float min, float max)
	{
		float w = min;
		if (choices != null)
		{
			for (int i = 0; i < choices.Length; i++)
			{
				w = Math.Max(w, EstimateTextWidth(choices[i], Math.Max(12, GetUiFontSize() - 2)) + 34f);
			}
		}
		return Math.Min(max, Math.Max(min, w));
	}

	private void SetProvider(int value)
	{
		SaveCurrentProviderModel();
		providerIndex = Math.Max(0, Math.Min(value, providerNames.Length - 1));
		modelIndex = ModelIndexFromValue(providerIndex);
		SaveSettings();
		providerDropdownOpen = false;
		modelDropdownOpen = false;
		ShowTab(activeTab);
	}

	private void SaveCurrentProviderModel()
	{
		string[] models = CurrentModels();
		int index = Math.Max(0, Math.Min(modelIndex, models.Length - 1));
		string selectedModel = ModelValue(models[index]);
		if (providerIndex == 1)
		{
			AICharacterMemoryDialogueRuntime.MimoPlanModelSetting = selectedModel;
		}
		else if (providerIndex == 2)
		{
			AICharacterMemoryDialogueRuntime.MimoTokenModelSetting = selectedModel;
		}
		else
		{
			AICharacterMemoryDialogueRuntime.DeepSeekModelSetting = selectedModel;
		}
	}

	private void ResetPreviewSettings()
	{
		providerIndex = 0;
		modelIndex = 0;
		autoScroll = true;
		debugDetailsMode = false;
		showSummaryBubble = true;
		apiTimeout = "30";
		memoryChance = 30;
		monologueWeight = 30;
		companionTalkWeight = 70;
		memoryQuoteCount = 3;
		cooldownSeconds = "1";
		nearbyRange = "8";
		minRounds = 2;
		maxRounds = 2;
		minDialogueWords = 20;
		maxDialogueWords = 45;
		minSummaryWords = 40;
		maxSummaryWords = 70;
		commandEventWords = 20;
		bubbleDisplaySeconds = "4";
		replyBubbleGap = "1";
		dialogueGap = "5";
		opacityPercent = 30;
		fontSizeValue = "36";
		windowWidthValue = "1180";
		windowHeightValue = "820";
		debugRowGap = 10;
		debugLabelWidth = 110;
		debugControlGap = 0;
		debugColumnGap = 60;
		debugSettingsLeft = 0;
		debugChatSidePadding = 0;
		debugChatVerticalPadding = 0;
		debugChatInnerGap = 12;
		debugChatRoundGap = 10;
		maxChatRounds = 10;
		debugSecondColumnOffset = -50;
		SaveSettings();
	}

	private void LoadSettings()
	{
		AICharacterMemoryDialogueRuntime.ReloadConfigFromFile();
		providerIndex = ProviderIndexFromValue(AICharacterMemoryDialogueRuntime.ActiveProviderSetting);
		modelIndex = ModelIndexFromValue(providerIndex);
		autoScroll = true;
		debugDetailsMode = AICharacterMemoryDialogueRuntime.DebugModeSetting;
		showSummaryBubble = AICharacterMemoryDialogueRuntime.ShowSummaryBubbleSetting;
		apiTimeout = Math.Max(0, AICharacterMemoryDialogueRuntime.ApiTimeoutMsSetting / 1000).ToString(CultureInfo.InvariantCulture);
		userPromptPrefix = AICharacterMemoryDialogueRuntime.UserPromptPrefixSetting;
		mimoPlanBaseUrl = AICharacterMemoryDialogueRuntime.MimoPlanBaseUrlSetting;
		memoryChance = AICharacterMemoryDialogueRuntime.MemoryReferenceChancePercentSetting;
		monologueWeight = AICharacterMemoryDialogueRuntime.MonologueWeightSetting;
		companionTalkWeight = AICharacterMemoryDialogueRuntime.CompanionTalkWeightSetting;
		SetCommunicationWeights(monologueWeight);
		memoryQuoteCount = AICharacterMemoryDialogueRuntime.MemoryReferenceCountSetting;
		cooldownSeconds = AICharacterMemoryDialogueRuntime.AiTriggerCooldownSecondsSetting.ToString("0", CultureInfo.InvariantCulture);
		nearbyRange = AICharacterMemoryDialogueRuntime.NearbyRadiusSetting.ToString(CultureInfo.InvariantCulture);
		minRounds = AICharacterMemoryDialogueRuntime.MinDialogueRoundsSetting;
		maxRounds = AICharacterMemoryDialogueRuntime.MaxDialogueRoundsSetting;
		minDialogueWords = AICharacterMemoryDialogueRuntime.MinDialogueWordsSetting;
		maxDialogueWords = AICharacterMemoryDialogueRuntime.MaxDialogueWordsSetting;
		minSummaryWords = AICharacterMemoryDialogueRuntime.MinSummaryWordsSetting;
		maxSummaryWords = AICharacterMemoryDialogueRuntime.MaxSummaryWordsSetting;
		commandEventWords = AICharacterMemoryDialogueRuntime.CommandEventWordsSetting;
		bubbleDisplaySeconds = AICharacterMemoryDialogueRuntime.BubbleDisplaySecondsSetting.ToString("0", CultureInfo.InvariantCulture);
		replyBubbleGap = AICharacterMemoryDialogueRuntime.ReplyBubbleGapSecondsSetting.ToString("0", CultureInfo.InvariantCulture);
		dialogueGap = AICharacterMemoryDialogueRuntime.DialogueLineIntervalSetting.ToString("0", CultureInfo.InvariantCulture);
		opacityPercent = TransparencyPercentFromAlpha(AICharacterMemoryDialogueRuntime.WindowFrameAlphaSetting);
		fontSizeValue = AICharacterMemoryDialogueRuntime.FontSizeSetting.ToString(CultureInfo.InvariantCulture);
		windowWidthValue = AICharacterMemoryDialogueRuntime.WindowWidthSetting.ToString("0", CultureInfo.InvariantCulture);
		windowHeightValue = AICharacterMemoryDialogueRuntime.WindowHeightSetting.ToString("0", CultureInfo.InvariantCulture);
		debugChatRoundGap = AICharacterMemoryDialogueRuntime.DebugChatRoundGapSetting;
		maxChatRounds = AICharacterMemoryDialogueRuntime.MaxChatRoundsSetting;
	}

	private void SaveSettings()
	{
		providerIndex = Math.Max(0, Math.Min(providerIndex, providerNames.Length - 1));
		modelIndex = Math.Max(0, Math.Min(modelIndex, CurrentModels().Length - 1));
		AICharacterMemoryDialogueRuntime.ActiveProviderSetting = ProviderValue(providerIndex);
		string selectedModel = ModelValue(CurrentModels()[modelIndex]);
		if (providerIndex == 1)
		{
			AICharacterMemoryDialogueRuntime.MimoPlanModelSetting = selectedModel;
		}
		else if (providerIndex == 2)
		{
			AICharacterMemoryDialogueRuntime.MimoTokenModelSetting = selectedModel;
		}
		else
		{
			AICharacterMemoryDialogueRuntime.DeepSeekModelSetting = selectedModel;
		}
		AICharacterMemoryDialogueRuntime.DebugModeSetting = debugDetailsMode;
		AICharacterMemoryDialogueRuntime.ShowSummaryBubbleSetting = showSummaryBubble;
		AICharacterMemoryDialogueRuntime.ApiTimeoutMsSetting = ParseIntClamped(apiTimeout, 30, 0, 300) * 1000;
		AICharacterMemoryDialogueRuntime.UserPromptPrefixSetting = userPromptPrefix;
		AICharacterMemoryDialogueRuntime.MimoPlanBaseUrlSetting = mimoPlanBaseUrl;
		AICharacterMemoryDialogueRuntime.MemoryReferenceChancePercentSetting = memoryChance;
		SetCommunicationWeights(monologueWeight);
		AICharacterMemoryDialogueRuntime.MonologueWeightSetting = monologueWeight;
		AICharacterMemoryDialogueRuntime.CompanionTalkWeightSetting = companionTalkWeight;
		AICharacterMemoryDialogueRuntime.MemoryReferenceCountSetting = memoryQuoteCount;
		AICharacterMemoryDialogueRuntime.AiTriggerCooldownSecondsSetting = ParseFloatClamped(cooldownSeconds, AICharacterMemoryDialogueRuntime.AiTriggerCooldownSecondsSetting, 0f, 300f);
		AICharacterMemoryDialogueRuntime.NearbyRadiusSetting = ParseIntClamped(nearbyRange, AICharacterMemoryDialogueRuntime.NearbyRadiusSetting, 0, 50);
		if (minRounds > maxRounds) minRounds = maxRounds;
		if (maxRounds < minRounds) maxRounds = minRounds;
		if (minDialogueWords > maxDialogueWords) minDialogueWords = maxDialogueWords;
		if (maxDialogueWords < minDialogueWords) maxDialogueWords = minDialogueWords;
		if (minSummaryWords > maxSummaryWords) minSummaryWords = maxSummaryWords;
		if (maxSummaryWords < minSummaryWords) maxSummaryWords = minSummaryWords;
		commandEventWords = Math.Max(5, Math.Min(80, commandEventWords));
		AICharacterMemoryDialogueRuntime.MaxDialogueRoundsSetting = maxRounds;
		AICharacterMemoryDialogueRuntime.MinDialogueRoundsSetting = minRounds;
		AICharacterMemoryDialogueRuntime.MaxDialogueWordsSetting = maxDialogueWords;
		AICharacterMemoryDialogueRuntime.MinDialogueWordsSetting = minDialogueWords;
		AICharacterMemoryDialogueRuntime.MaxSummaryWordsSetting = maxSummaryWords;
		AICharacterMemoryDialogueRuntime.MinSummaryWordsSetting = minSummaryWords;
		AICharacterMemoryDialogueRuntime.CommandEventWordsSetting = commandEventWords;
		maxRounds = AICharacterMemoryDialogueRuntime.MaxDialogueRoundsSetting;
		minRounds = AICharacterMemoryDialogueRuntime.MinDialogueRoundsSetting;
		maxDialogueWords = AICharacterMemoryDialogueRuntime.MaxDialogueWordsSetting;
		minDialogueWords = AICharacterMemoryDialogueRuntime.MinDialogueWordsSetting;
		maxSummaryWords = AICharacterMemoryDialogueRuntime.MaxSummaryWordsSetting;
		minSummaryWords = AICharacterMemoryDialogueRuntime.MinSummaryWordsSetting;
		commandEventWords = AICharacterMemoryDialogueRuntime.CommandEventWordsSetting;
		AICharacterMemoryDialogueRuntime.BubbleDisplaySecondsSetting = ParseFloatClamped(bubbleDisplaySeconds, AICharacterMemoryDialogueRuntime.BubbleDisplaySecondsSetting, 1f, 30f);
		AICharacterMemoryDialogueRuntime.ReplyBubbleGapSecondsSetting = ParseFloatClamped(replyBubbleGap, AICharacterMemoryDialogueRuntime.ReplyBubbleGapSecondsSetting, 0f, 30f);
		AICharacterMemoryDialogueRuntime.DialogueLineIntervalSetting = ParseFloatClamped(dialogueGap, AICharacterMemoryDialogueRuntime.DialogueLineIntervalSetting, 0f, 60f);
		AICharacterMemoryDialogueRuntime.WindowFrameAlphaSetting = AlphaFromTransparencyPercent(opacityPercent);
		AICharacterMemoryDialogueRuntime.FontSizeSetting = ParseIntClamped(fontSizeValue, AICharacterMemoryDialogueRuntime.FontSizeSetting, 12, 36);
		AICharacterMemoryDialogueRuntime.WindowWidthSetting = ParseFloatClamped(windowWidthValue, AICharacterMemoryDialogueRuntime.WindowWidthSetting, MinWindowWidth, 1800f);
		AICharacterMemoryDialogueRuntime.WindowHeightSetting = ParseFloatClamped(windowHeightValue, AICharacterMemoryDialogueRuntime.WindowHeightSetting, MinWindowHeight, 1200f);
		AICharacterMemoryDialogueRuntime.DebugChatRoundGapSetting = debugChatRoundGap;
		AICharacterMemoryDialogueRuntime.MaxChatRoundsSetting = maxChatRounds;
		AICharacterMemoryDialogueRuntime.SaveConfigToFile();
	}

	private void SetCommunicationWeights(int monologue)
	{
		monologueWeight = Math.Max(0, Math.Min(100, monologue));
		companionTalkWeight = 100 - monologueWeight;
	}

	private void SyncVisualState()
	{
		fontSizeValue = ParseIntClamped(fontSizeValue, 12, 12, 36).ToString(CultureInfo.InvariantCulture);
		currentUiFontSize = ParseIntClamped(fontSizeValue, 12, 12, 36);
		currentBodyFontSize = currentUiFontSize;
		opacityPercent = ClampTransparencyPercent(opacityPercent);
		currentOpacityAlpha = AlphaFromTransparencyPercent(opacityPercent);
	}

	private static int GetUiFontSize()
	{
		return currentUiFontSize;
	}

	private static int GetBodyFontSize()
	{
		return currentBodyFontSize;
	}

	private float CurrentWindowWidth()
	{
		return Math.Max(MinWindowWidth, ParseFloatClamped(windowWidthValue, WindowWidth, MinWindowWidth, 1800f));
	}

	private float CurrentWindowHeight()
	{
		return Math.Max(MinWindowHeight, ParseFloatClamped(windowHeightValue, WindowHeight, MinWindowHeight, 1200f));
	}

	private float CurrentContentWidth()
	{
		return Math.Max(24f, CurrentWindowWidth() - ContentX * 2f);
	}

	private float CurrentContentHeight()
	{
		return Math.Max(24f, CurrentWindowHeight() - ContentY - 12f);
	}

	public float WindowAlpha()
	{
		if (inputOverlay != null)
		{
			return 1f;
		}
		if (activeTab != 0)
		{
			return 1f;
		}
		return currentOpacityAlpha;
	}

	private Color BorderColor()
	{
		return new Color(0.58f, 0.49f, 0.34f, WindowAlpha());
	}

	private Color WindowFillColor()
	{
		return new Color(0.045f, 0.04f, 0.035f, WindowAlpha() * 0.92f);
	}

	private Color TitleFillColor()
	{
		return new Color(0.18f, 0.14f, 0.1f, WindowAlpha());
	}

	private static int ParseIntClamped(string raw, int fallback, int min, int max)
	{
		int value;
		if (!int.TryParse(raw, out value)) value = fallback;
		return Math.Max(min, Math.Min(max, value));
	}

	private static float ParseFloatClamped(string raw, float fallback, float min, float max)
	{
		float value;
		if (!float.TryParse(raw, out value)) value = fallback;
		return Math.Max(min, Math.Min(max, value));
	}

	private static int ClampTransparencyPercent(int value)
	{
		return Math.Max(0, Math.Min(MaxTransparencyPercent, value));
	}

	private static float ClampWindowAlpha(float value)
	{
		return Math.Max(MinWindowAlpha, Math.Min(1f, value));
	}

	private static float AlphaFromTransparencyPercent(int transparency)
	{
		return ClampWindowAlpha(1f - ClampTransparencyPercent(transparency) / 100f);
	}

	private static int TransparencyPercentFromAlpha(float alpha)
	{
		return ClampTransparencyPercent((int)Math.Round((1f - ClampWindowAlpha(alpha)) * 100f));
	}

	private static Color MutedTextColor()
	{
		return TextColor(0.82f, 0.76f, 0.64f, 1f);
	}

	private static Color TextColor(float r, float g, float b, float a)
	{
		return new Color(r, g, b, a);
	}

	private void AddPage(GObject obj)
	{
		if (settingsContent != null)
		{
			settingsContent.AddChild(obj);
			UpdateSettingsContentHeight(obj);
		}
		else
		{
			panel.AddChild(obj);
		}
		pageObjects.Add(obj);
	}

	private void AddPageToPanel(GObject obj)
	{
		panel.AddChild(obj);
		pageObjects.Add(obj);
	}

	private void UpdateSettingsContentHeight(GObject obj)
	{
		if (settingsContent == null || settingsList == null || obj == null) return;
		float bottom = obj.y + obj.height + 24f;
		if (bottom > settingsContent.height)
		{
			settingsContent.SetSize(settingsContent.width, bottom);
			settingsList.SetBoundsChangedFlag();
			UpdateSettingsScrollAbility();
		}
	}

	private bool SettingsNeedsScroll()
	{
		return settingsContent != null && settingsList != null && settingsContent.height > settingsList.viewHeight + 1f;
	}

	private void UpdateSettingsScrollAbility()
	{
		if (settingsContent == null || settingsList == null || settingsList.scrollPane == null) return;
		bool needsScroll = SettingsNeedsScroll();
		if (!needsScroll)
		{
			settingsContent.SetSize(settingsContent.width, settingsList.viewHeight);
			settingsList.SetBoundsChangedFlag();
			settingsList.scrollPane.SetPercY(0f, false);
		}
		settingsList.scrollPane.mouseWheelEnabled = needsScroll;
		settingsList.scrollPane.UpdateScrollBarVisible();
	}

	private static float EstimateTextWidth(string text, int fontSize)
	{
		int units = TextUnits(text ?? "");
		return units * Math.Max(6f, fontSize * 0.48f);
	}

	private static GTextField NewText(string text, int size, Color color)
	{
		GTextField field = new GTextField();
		field.text = text ?? "";
		field.fontsize = size;
		field.color = new Color(color.r, color.g, color.b, color.a * ActiveUiAlpha());
		field.autoSize = AutoSizeType.None;
		field.singleLine = false;
		field.align = AlignType.Center;
		field.verticalAlign = VertAlignType.Middle;
		return field;
	}

	private static GTextField NewBodyText(string text, int size, Color color)
	{
		GTextField field = NewText(text, size, color);
		field.align = AlignType.Left;
		field.verticalAlign = VertAlignType.Middle;
		return field;
	}

	private GComponent NewButton(string text, float x, float y, float w, float h)
	{
		return NewOpaqueButton(text, x, y, w, h, null);
	}

	private GComponent NewButton(string text, float x, float y, float w, float h, EventCallback0 callback)
	{
		return NewOpaqueButton(text, x, y, w, h, callback);
	}

	private GComponent NewRepeatButton(string text, float x, float y, float w, float h, Action callback)
	{
		GComponent button = NewVisualButton(text, x, y, w, h, null);
		GGraph hit = new GGraph();
		hit.DrawRect(w, h, 0, Color.clear, new Color(1f, 1f, 1f, 0.01f));
		hit.SetXY(0f, 0f);
		hit.touchable = true;
		hit.onClick.Add((EventCallback0)delegate { StopRepeat(); });
		hit.onTouchBegin.Add((EventCallback0)delegate { StartRepeat(callback); });
		hit.onTouchEnd.Add((EventCallback0)delegate { StopRepeat(); });
		button.AddChild(hit);
		button.touchable = true;
		return button;
	}

	private void StartRepeat(Action action)
	{
		StopRepeat();
		if (action == null) return;
		repeatAction = action;
		action();
		Timers.inst.Add(0.35f, 1, RepeatDelayElapsed);
	}

	private void RepeatDelayElapsed(object param)
	{
		if (repeatAction == null) return;
		Timers.inst.Add(0.12f, 0, RepeatTick);
	}

	private void RepeatTick(object param)
	{
		if (repeatAction != null) repeatAction();
	}

	private void StopRepeat()
	{
		repeatAction = null;
		Timers.inst.Remove(RepeatDelayElapsed);
		Timers.inst.Remove(RepeatTick);
	}

	private GComponent NewValueButton(string text, float x, float y, float w, float h, EventCallback0 callback)
	{
		GComponent button = new GComponent();
		GGraph bg = new GGraph();
		bg.DrawRect(w, h, 1, new Color(0.50f, 0.43f, 0.30f, WindowAlpha()), new Color(0.08f, 0.07f, 0.055f, WindowAlpha() * 0.94f));
		bg.SetXY(0f, 0f);
		bg.SetSize(w, h);
		bg.touchable = false;
		button.AddChild(bg);

		GTextField label = NewText(text, Math.Max(12, GetUiFontSize() - 2), new Color(0.96f, 0.92f, 0.82f, 1f));
		label.SetXY(0f, 0f);
		label.SetSize(w, h);
		label.autoSize = AutoSizeType.None;
		label.singleLine = true;
		label.align = AlignType.Center;
		label.verticalAlign = VertAlignType.Middle;
		label.touchable = false;
		button.AddChild(label);

		GGraph hit = new GGraph();
		hit.DrawRect(w, h, 0, Color.clear, new Color(1f, 1f, 1f, 0.01f));
		hit.SetXY(0f, 0f);
		hit.touchable = true;
		if (callback != null) hit.onClick.Add((EventCallback0)delegate { callback(); });
		button.AddChild(hit);
		button.SetXY(x, y);
		button.SetSize(w, h);
		button.touchable = true;
		return button;
	}

	private static GComponent NewVisualButton(string text, float x, float y, float w, float h, EventCallback0 callback)
	{
		GComponent button = new GComponent();
		GGraph bg = new GGraph();
		bg.DrawRect(w, h, 1, ButtonBorderColor(), ButtonFillColor(false));
		bg.SetXY(0f, 0f);
		bg.SetSize(w, h);
		bg.touchable = false;
		button.AddChild(bg);
		GTextField label = NewText(text, Math.Max(12, GetUiFontSize() - 2), new Color(0.96f, 0.88f, 0.62f, 1f));
		label.SetXY(0f, 0f);
		label.SetSize(w, h);
		label.autoSize = AutoSizeType.None;
		label.singleLine = true;
		label.align = AlignType.Center;
		label.verticalAlign = VertAlignType.Middle;
		label.touchable = false;
		button.AddChild(label);
		button.data = bg;
		button.data2 = label;
		button.SetXY(x, y);
		button.SetSize(w, h);
		button.touchable = true;
		if (callback != null) button.onClick.Add((EventCallback0)delegate { callback(); });
		return button;
	}

	private GComponent NewOpaqueButton(string text, float x, float y, float w, float h, EventCallback0 callback)
	{
		GComponent button = NewVisualButton(text, x, y, w, h, null);
		GGraph hit = new GGraph();
		hit.DrawRect(w, h, 0, Color.clear, new Color(1f, 1f, 1f, 0.01f));
		hit.SetXY(0f, 0f);
		hit.touchable = true;
		hit.onClick.Add((EventCallback0)delegate
		{
			if (callback != null) callback();
		});
		button.AddChild(hit);
		button.touchable = true;
		return button;
	}

	private static void SetButtonSelected(GObject button, bool selected)
	{
		GGraph bg = button == null ? null : button.data as GGraph;
		if (bg == null) return;
		bg.DrawRect(button.width, button.height, 1, ButtonBorderColor(), ButtonFillColor(selected));
		GTextField label = button.data2 as GTextField;
		if (label != null)
		{
			label.color = new Color(0.96f, 0.88f, 0.62f, ActiveUiAlpha());
		}
	}

	private static void SetButtonText(GObject button, string text)
	{
		GTextField label = button == null ? null : button.data2 as GTextField;
		if (label != null)
		{
			label.text = text ?? "";
		}
	}

	private static Color ButtonBorderColor()
	{
		return new Color(0.72f, 0.62f, 0.42f, ActiveUiAlpha());
	}

	private static Color ButtonFillColor(bool selected)
	{
		float alpha = ActiveUiAlpha();
		return selected ? new Color(0.33f, 0.24f, 0.13f, alpha) : new Color(0.18f, 0.14f, 0.1f, alpha * 0.94f);
	}

	private static float ActiveUiAlpha()
	{
		AICharacterMemoryDialogueFairyWindow window = AICharacterMemoryDialogueRuntime.CurrentWindowForAlpha;
		if (window == null)
		{
			return 1f;
		}
		return window.WindowAlpha();
	}
}

public static class AICharacterMemoryDialogueRuntime
{
	public sealed class ChatRoundView
	{
		public int Id;

		public string[] Lines;
	}

	public static AICharacterMemoryDialogueFairyWindow CurrentWindowForAlpha
	{
		get
		{
			return fairyWindow;
		}
	}

	private sealed class NearbyNpc
	{
		public object Npc;

		public string Name;

		public ReadableEventContext Context;
	}

	private sealed class DialogueCandidate
	{
		public object Npc;

		public string Name;

		public int Key;

		public ReadableEventContext Context;
	}

	private sealed class CachedReadableEventContext
	{
		public ReadableEventContext Context;

		public float UntilRealtime;
	}

	private sealed class MonologuePromptData
	{
		public string NpcName;
		public string NpcLabel;
		public ReadableEventContext Context;
		public string Identity;
		public string Stage;
		public string GongName;
		public NpcReferenceStatus ReferenceStatus;
		public MoodSummary Mood;
		public string Health;
		public string Time;
		public string Season;
		public bool NeedsMemory;
		public RelatedNpcPromptData RelatedNpc;
		public string NearbyPlayers;
	}

	private sealed class DialoguePromptData
	{
		public string NpcNameA;
		public string NpcNameB;
		public ReadableEventContext ContextA;
		public ReadableEventContext ContextB;
		public string IdentityA;
		public string IdentityB;
		public string StageA;
		public string StageB;
		public string GongNameA;
		public string GongNameB;
		public NpcReferenceStatus ReferenceA;
		public NpcReferenceStatus ReferenceB;
		public MoodSummary MoodA;
		public MoodSummary MoodB;
		public string HealthA;
		public string HealthB;
		public string Relationship;
		public string Time;
		public string Season;
		public string MemoryA;
		public string MemoryB;
		public string NpcLabelA;
		public string NpcLabelB;
		public bool NeedsMemoryA;
		public bool NeedsMemoryB;
	}

	private sealed class RelatedNpcPromptData
	{
		public string Label;
		public string Identity;
		public string Stage;
		public string GongName;
		public MoodSummary Mood;
		public string Health;
	}

	private sealed class PendingWrite
	{
		public object Npc;

		public int About;

		public string Text;

		public float DuePlayTime;

		public int DebugId;

		public string SpeakerName;

		public string Status;

		public bool ShowInDebug;

		public int SessionGeneration;

		public int TraceId;
	}

	private sealed class PendingLine
	{
		public object Npc;

		public int About;

		public string Text;

		public float DuePlayTime;

		public int DebugId;

		public string SpeakerName;

		public int LineIndex;

		public float DisplaySeconds;

		public string MemoryText;

		public string MemoryStatus;

		public bool ShowInDebug;

		public int SessionGeneration;

		public int TraceId;

	}

	private sealed class DebugEntry
	{
		public int Id;

		public string Time;

		public string Title;

		public string Prompt;

		public string AiOutput;

		public string FinalText;

		public string Status;

		public readonly List<string> Messages = new List<string>();
	}

	private sealed class DialogueDraft
	{
		public readonly List<string> Lines = new List<string>();

		public string SummaryA;

		public string SummaryB;
	}

	private sealed class CommandEventPromptData
	{
		public object Npc;

		public object Target;

		public string EventKind;

		public string EventText;

		public string NpcName;

		public string NpcLabel;

		public string Identity;

		public string Stage;

		public string GongName;

		public string CombatFabao;

		public MoodSummary Mood;

		public string Health;

		public string Time;

		public string Season;

		public string TargetName;

		public string TargetText;

		public string TargetRelationText;
	}

	private sealed class ReadableEventContext
	{
		public string ActionText;

		public string ActionCategory;

		public object NpcTarget;

		public string NpcTargetName;

		public object ThingTarget;

		public string ThingTargetName;

		public string ThingTargetText;

		public object LocationTarget;

		public string LocationText;

		public string ObjectName;

		public object ObjectRef;

		public string ObjectDefId;

		public string ObjectText;

		public string WorkText;

		public string PlaceText;

		public string Summary;

		public string EventText;
	}

	private sealed class NpcReferenceStatus
	{
		public NpcWorldRole Role;

		public string RoleLabel;

		public string Affiliation;

		public string ReferenceRelation;

		public string Intent;

		public string AttackReason;

		public string TargetName;

		public bool IsPlayerSectMember;

		public bool IsJoiner;

		public bool IsAttacker;

		public bool IsFriendlyExternal;

		public SchoolRelationContext SchoolRelation;
	}

	private sealed class CachedNpcReferenceStatus
	{
		public float UntilRealtime;

		public NpcReferenceStatus Status;
	}

	private sealed class CachedIdentityProfile
	{
		public float UntilRealtime;

		public string Profile;
	}

	private sealed class CachedRelationshipSummary
	{
		public float UntilRealtime;

		public string Summary;
	}

	private enum NpcWorldRole
	{
		Unknown,
		PlayerSectMember,
		Joiner,
		Attacker,
		SubmittedExternal,
		FriendlyExternal,
		NeutralExternal,
		HostileExternal
	}

	private sealed class SchoolRelationContext
	{
		public int SchoolId;

		public bool HasSchoolId;

		public bool RelationKnown;

		public int Relation;

		public bool IsSubmittedToPlayer;

		public bool IsFriendlyToPlayer;

		public bool IsHostileToPlayer;

		public string PowerSuzerain;

		public string PowerSubmissionDay;

		public string PowerState;

		public string DebugText;
	}

	private sealed class DailyTalkTarget
	{
		public string Kind;

		public object Partner;
	}

	private sealed class TimedEventSelection
	{
		public string Category;

		public string Mode;

		public string Subtype;

		public object Partner;

		public int Rounds;
	}

	private sealed class OneShotActiveBubbleEvent
	{
		public string Kind { get; set; }

		public object Speaker { get; set; }

		public object Target { get; set; }

		public string Text { get; set; }

		public string CooldownGroup { get; set; }
	}

	private sealed class PendingCommandEvent
	{
		public object Npc;

		public object Target;

		public string EventKind;

		public string EventText;

		public string Source;

		public double CreatedGameClock;

		public bool RequireGameClockAdvance;
	}

	private sealed class CommandEventRequest
	{
		public object Npc;

		public object Target;

		public string EventKind;

		public string EventText;

		public string Source;

		public string ObjectId;

		public bool RequireGameClockAdvance;
	}

	private sealed class MoodEntry
	{
		public string Id;

		public string Name;

		public string Text;

		public float Value;

		public int Count;
	}

	private sealed class MoodSummary
	{
		public string Positive;

		public string Negative;
	}

	private sealed class HealthDamageSummary
	{
		public string Part;

		public float Integrity;

		public string Damage;

		public int Priority;

		public bool HasIntegrityLoss;
	}

	private sealed class FeatureIdentity
	{
		public string Id;

		public string Name;

		public string Text;
	}

	private const string HarmonyId = "local.ai.character.memory.dialogue";

	private const int MaxListItems = 8;

	private const float DefaultDialogueLineInterval = 5f;

	private const float DefaultBubbleDisplaySeconds = 4f;

	private const float DefaultReplyBubbleGapSeconds = 1f;

	private static bool ActiveBubblesTemporarilyDisabled = false;

	private const float WorldStabilizeDelaySeconds = 5f;


	private const float DefaultAiTriggerCooldownSeconds = 1f;

	private const float PlaybackClockCheckInterval = 0.25f;

	private const float WindowRecoverCheckInterval = 2f;

	private const float DialogueCandidateCacheSeconds = 20f;

	private const float DefaultSummaryWriteGapSeconds = 0.5f;

	private const int DefaultNearbyRadius = 8;

	private const int DefaultMaxChatRounds = 10;

	private const int DefaultApiTimeoutMs = 30000;

	private static readonly bool EnableRuntimeFileLog = false;

	private const long MaxRuntimeLogBytes = 2L * 1024L * 1024L;

	private const int RuntimeLogKeepChars = 1024 * 1024;

	private const int DefaultFontSize = 36;

	private const float DefaultWindowWidth = 1180f;

	private const float DefaultWindowHeight = 820f;

	private const float MinWindowWidthSetting = 350f;

	private const float MinWindowHeightSetting = 250f;

	private const float DefaultWindowFrameAlpha = 0.70f;

	private const int DefaultMemoryReferenceChancePercent = 30;

	private const int DefaultMemoryReferenceCount = 3;

	private const int DefaultMinDialogueRounds = 2;

	private const int DefaultMaxDialogueRounds = 2;

	private const int DefaultMinDialogueWords = 20;

	private const int DefaultMaxDialogueWords = 45;

	private const int DefaultMinSummaryWords = 40;

	private const int DefaultMaxSummaryWords = 70;

	private const int DefaultCommandEventWords = 20;

	private static bool initialized;

	private static bool suppressMemoryPrefix;

	private static bool suppressDialogBubblePrefix;

	private static bool debugWindowCreated;

	private static AICharacterMemoryDialogueFairyWindow fairyWindow;

	private static float nextWindowRecoverCheckRealtime;

	private static string logFilePath;

	private static string configFilePath;

	private static int apiCalls;

	private static int debugSequence;

	private static string lastApiErrorMessage;

	private static string activeProvider = "DeepSeek";

	private static string deepSeekModel = "deepseek-v4-flash";

	private static string deepSeekApiKey = "";

	private static string mimoPlanModel = "mimo-v2.5";

	private static string mimoPlanApiKey = "";

	private static string mimoPlanBaseUrl = "https://token-plan-cn.xiaomimimo.com/v1";

	private static string mimoTokenModel = "mimo-v2.5";

	private static string mimoTokenApiKey = "";

	private static int apiTimeoutMs = 30000;

	private static int fontSize = 36;

	private static float windowWidth = 1180f;

	private static float windowHeight = 820f;

	private static float windowFrameAlpha = DefaultWindowFrameAlpha;

	private static int maxChatRounds = DefaultMaxChatRounds;

	private static int debugChatRoundGap = 10;

	private static float dialogueLineInterval = 5f;

	private static float bubbleDisplaySeconds = DefaultBubbleDisplaySeconds;

	private static float replyBubbleGapSeconds = DefaultReplyBubbleGapSeconds;

	private static float summaryWriteGapSeconds = 0.5f;

	private static float aiTriggerCooldownSeconds = 1f;

	private static int nearbyRadius = 8;

	private static int dialogueChancePercent = 70;

	private static int memoryReferenceChancePercent = 30;

	private static int monologueWeight = 30;

	private static int companionTalkWeight = 70;

	private static int enemyTalkWeight = 35;

	private static int memoryReferenceCount = 3;

	private static int minDialogueRounds = 2;

	private static int maxDialogueRounds = 2;

	private static int minDialogueWords = DefaultMinDialogueWords;

	private static int maxDialogueWords = DefaultMaxDialogueWords;

	private static int minSummaryWords = DefaultMinSummaryWords;

	private static int maxSummaryWords = DefaultMaxSummaryWords;

	private static int commandEventWords = DefaultCommandEventWords;

	private static string userPromptPrefix = "";

	private static bool showFullPrompt = false;

	private static bool showRawAiOutput = false;

	private static bool showSummaryBubble = true;

	private static bool showDebugWindow = true;

	private static bool gameSessionActive;

	private static int activeMapSignature;

	private static int runtimeSessionGeneration;

	private static float dialogueLockedUntil;

	private static bool dialogueInProgress;

	private static float dialoguePlayClock;

	private static float lastPlaybackCheckTime;

	private static double lastPlaybackGameClock = -1.0;

	private static bool dialoguePlaybackCanProcessFrame;

	private static float worldReadyRealtime;

	private static float aiCooldownUntilPlayClock;

	private static float nextDailyTriggerPlayClock;

	private static float dialogueCandidateCacheUntilRealtime;

	private static readonly List<DialogueCandidate> DialogueCandidateCache = new List<DialogueCandidate>();

	private static readonly Dictionary<int, CachedNpcReferenceStatus> NpcReferenceStatusCache = new Dictionary<int, CachedNpcReferenceStatus>();

	private static readonly Dictionary<int, CachedNpcReferenceStatus> NpcPairStatusCache = new Dictionary<int, CachedNpcReferenceStatus>();

	private static readonly Dictionary<int, CachedIdentityProfile> IdentityProfileCache = new Dictionary<int, CachedIdentityProfile>();

	private static readonly Dictionary<string, CachedRelationshipSummary> RelationshipSummaryCache = new Dictionary<string, CachedRelationshipSummary>();

	private static readonly Dictionary<int, CachedReadableEventContext> ReadableEventContextCache = new Dictionary<int, CachedReadableEventContext>();

	private static readonly object ReflectionCacheLock = new object();

	private static readonly Dictionary<string, Type> TypeLookupCache = new Dictionary<string, Type>();

	private static readonly HashSet<string> MissingTypeLookupCache = new HashSet<string>();

	private static readonly Dictionary<string, MemberInfo> MemberLookupCache = new Dictionary<string, MemberInfo>();

	private static readonly HashSet<string> MissingMemberLookupCache = new HashSet<string>();

	private static readonly Dictionary<string, MethodInfo[]> MethodLookupCache = new Dictionary<string, MethodInfo[]>();

	private static readonly Dictionary<int, float> ActiveCommandEventCooldowns = new Dictionary<int, float>();

	private static readonly Dictionary<int, PendingCommandEvent> PendingCommandEventsWhilePaused = new Dictionary<int, PendingCommandEvent>();

	private static readonly object PendingCommandEventLock = new object();

	private static readonly System.Random Rng = new System.Random();

	private static readonly string[] DailyDialogueEvents = new string[]
	{
		"闲聊", "关心", "吐槽", "请教", "鼓励", "争执", "交流心得", "担心", "安慰", "提醒", "佩服", "打趣"
	};

	private static readonly string[] DailyMonologueEvents = new string[]
	{
		"自语-日常", "自语-情绪抱怨", "自语-胡思乱想", "自语-感悟", "自语-担心", "自语-期盼", "自语-得意"
	};

	private static readonly Dictionary<string, string> OfficialReincarnatorProfiles = new Dictionary<string, string>();

	private static readonly Dictionary<string, string> CustomNpcInfoDescriptions = new Dictionary<string, string>();

	private static bool profileMappingsLoaded;

	private static readonly object PendingLock = new object();

	private static readonly object DebugLock = new object();

	private static readonly Queue<PendingWrite> PendingWrites = new Queue<PendingWrite>();

	private static readonly Queue<PendingLine> PendingDialogueLines = new Queue<PendingLine>();

	private static readonly object PromptCaptureLock = new object();

	private static readonly Queue<Action> PendingPromptCaptures = new Queue<Action>();

	private static readonly List<DebugEntry> DebugEntries = new List<DebugEntry>();

	private static int debugEntriesVersion;

	private static readonly object LogLock = new object();

	private static readonly Queue<string> PendingLogLines = new Queue<string>();

	private static bool logWriterRunning;

	private static readonly object PerfTraceLock = new object();

	private static readonly Queue<string> RecentPerfTraceLines = new Queue<string>();

	private const int MaxRecentPerfTraceLines = 80;

	private static readonly DateTime PerfTraceEpochUtc = DateTime.UtcNow;

	private static readonly bool PerfTracingEnabled = false;

	private static int nextPerfTraceId;

	private static float nextPerfRecentDumpRealtime;

	private static readonly object ConfigSaveLock = new object();

	private static int configSaveVersion;

	public static int DebugVersion
	{
		get
		{
			return debugEntriesVersion;
		}
	}

	public static int FontSizeSetting
	{
		get
		{
			return fontSize;
		}
		set
		{
			fontSize = ClampInt(value, 14, 80);
		}
	}

	public static float WindowWidthSetting
	{
		get
		{
			return windowWidth;
		}
		set
		{
			windowWidth = Math.Max(MinWindowWidthSetting, Math.Min(2400f, value));
		}
	}

	public static float WindowHeightSetting
	{
		get
		{
			return windowHeight;
		}
		set
		{
			windowHeight = Math.Max(MinWindowHeightSetting, Math.Min(1600f, value));
		}
	}

	public static int MaxChatRoundsSetting
	{
		get
		{
			return maxChatRounds;
		}
		set
		{
			maxChatRounds = ClampInt(value, 1, 50);
			TrimDebugEntries();
		}
	}

	public static int DebugChatRoundGapSetting
	{
		get
		{
			return debugChatRoundGap;
		}
		set
		{
			debugChatRoundGap = ClampInt(value, 0, 80);
		}
	}

	public static bool DebugModeSetting
	{
		get
		{
			return showFullPrompt;
		}
		set
		{
			if (showFullPrompt == value && showRawAiOutput == value)
			{
				return;
			}
			showFullPrompt = value;
			showRawAiOutput = value;
			lock (DebugLock)
			{
				debugEntriesVersion++;
			}
		}
	}

	public static bool ShowSummaryBubbleSetting
	{
		get
		{
			return showSummaryBubble;
		}
		set
		{
			showSummaryBubble = value;
		}
	}

	public static string ActiveProviderSetting
	{
		get
		{
			return activeProvider;
		}
		set
		{
			activeProvider = NormalizeProvider(value);
		}
	}

	public static string DeepSeekModelSetting
	{
		get
		{
			return deepSeekModel;
		}
		set
		{
			deepSeekModel = NormalizeDeepSeekModel(value);
		}
	}

	public static string DeepSeekApiKeySetting
	{
		get
		{
			return deepSeekApiKey;
		}
		set
		{
			deepSeekApiKey = (value ?? "").Trim();
		}
	}

	public static string MimoPlanModelSetting
	{
		get
		{
			return mimoPlanModel;
		}
		set
		{
			mimoPlanModel = NormalizeMimoModel(value);
		}
	}

	public static string MimoPlanApiKeySetting
	{
		get
		{
			return mimoPlanApiKey;
		}
		set
		{
			mimoPlanApiKey = (value ?? "").Trim();
		}
	}

	public static string MimoPlanBaseUrlSetting
	{
		get
		{
			return mimoPlanBaseUrl;
		}
		set
		{
			mimoPlanBaseUrl = NormalizeBaseUrl(value, "https://token-plan-cn.xiaomimimo.com/v1");
		}
	}

	public static string MimoTokenModelSetting
	{
		get
		{
			return mimoTokenModel;
		}
		set
		{
			mimoTokenModel = NormalizeMimoModel(value);
		}
	}

	public static string MimoTokenApiKeySetting
	{
		get
		{
			return mimoTokenApiKey;
		}
		set
		{
			mimoTokenApiKey = (value ?? "").Trim();
		}
	}

	public static int ApiTimeoutMsSetting
	{
		get
		{
			return apiTimeoutMs;
		}
		set
		{
			apiTimeoutMs = ClampInt(value, 3000, 120000);
		}
	}

	public static int DialogueChancePercentSetting
	{
		get
		{
			return dialogueChancePercent;
		}
		set
		{
			dialogueChancePercent = ClampInt(value, 0, 100);
		}
	}

	public static int MemoryReferenceChancePercentSetting
	{
		get
		{
			return memoryReferenceChancePercent;
		}
		set
		{
			memoryReferenceChancePercent = ClampInt(value, 0, 100);
		}
	}

	public static int MonologueWeightSetting
	{
		get
		{
			return monologueWeight;
		}
		set
		{
			monologueWeight = ClampInt(value, 0, 100);
		}
	}

	public static int CompanionTalkWeightSetting
	{
		get
		{
			return companionTalkWeight;
		}
		set
		{
			companionTalkWeight = ClampInt(value, 0, 100);
		}
	}

	public static int EnemyTalkWeightSetting
	{
		get
		{
			return enemyTalkWeight;
		}
		set
		{
			enemyTalkWeight = ClampInt(value, 0, 999);
		}
	}

	public static int MemoryReferenceCountSetting
	{
		get
		{
			return memoryReferenceCount;
		}
		set
		{
			memoryReferenceCount = ClampInt(value, 0, 10);
		}
	}

	public static int MinDialogueRoundsSetting
	{
		get
		{
			return minDialogueRounds;
		}
		set
		{
			minDialogueRounds = ClampInt(value, 1, 8);
			if (maxDialogueRounds < minDialogueRounds)
			{
				maxDialogueRounds = minDialogueRounds;
			}
		}
	}

	public static int MaxDialogueRoundsSetting
	{
		get
		{
			return maxDialogueRounds;
		}
		set
		{
			maxDialogueRounds = ClampInt(value, 1, 8);
			if (minDialogueRounds > maxDialogueRounds)
			{
				minDialogueRounds = maxDialogueRounds;
			}
		}
	}

	public static int MinDialogueWordsSetting
	{
		get
		{
			return minDialogueWords;
		}
		set
		{
			minDialogueWords = ClampInt(value, 5, 120);
			if (maxDialogueWords < minDialogueWords)
			{
				maxDialogueWords = minDialogueWords;
			}
		}
	}

	public static int MaxDialogueWordsSetting
	{
		get
		{
			return maxDialogueWords;
		}
		set
		{
			maxDialogueWords = ClampInt(value, 5, 120);
			if (minDialogueWords > maxDialogueWords)
			{
				minDialogueWords = maxDialogueWords;
			}
		}
	}

	public static int MinSummaryWordsSetting
	{
		get
		{
			return minSummaryWords;
		}
		set
		{
			minSummaryWords = ClampInt(value, 10, 160);
			if (maxSummaryWords < minSummaryWords)
			{
				maxSummaryWords = minSummaryWords;
			}
		}
	}

	public static int MaxSummaryWordsSetting
	{
		get
		{
			return maxSummaryWords;
		}
		set
		{
			maxSummaryWords = ClampInt(value, 10, 160);
			if (minSummaryWords > maxSummaryWords)
			{
				minSummaryWords = maxSummaryWords;
			}
		}
	}

	public static int CommandEventWordsSetting
	{
		get
		{
			return commandEventWords;
		}
		set
		{
			commandEventWords = ClampInt(value, 5, 80);
		}
	}

	public static string UserPromptPrefixSetting
	{
		get
		{
			return userPromptPrefix ?? "";
		}
		set
		{
			userPromptPrefix = value ?? "";
		}
	}

	public static float AiTriggerCooldownSecondsSetting
	{
		get
		{
			return aiTriggerCooldownSeconds;
		}
		set
		{
			float next = Math.Max(0f, Math.Min(300f, value));
			if (Math.Abs(aiTriggerCooldownSeconds - next) < 0.001f)
			{
				aiTriggerCooldownSeconds = next;
				return;
			}
			aiTriggerCooldownSeconds = next;
			if (dialoguePlayClock > 0f && !IsDialogueBusy())
			{
				aiCooldownUntilPlayClock = dialoguePlayClock + aiTriggerCooldownSeconds;
				nextDailyTriggerPlayClock = aiCooldownUntilPlayClock;
			}
		}
	}

	public static int NearbyRadiusSetting
	{
		get
		{
			return nearbyRadius;
		}
		set
		{
			nearbyRadius = ClampInt(value, 0, 50);
		}
	}

	public static float DialogueLineIntervalSetting
	{
		get
		{
			return dialogueLineInterval;
		}
		set
		{
			dialogueLineInterval = Math.Max(0f, Math.Min(60f, value));
		}
	}

	public static float BubbleDisplaySecondsSetting
	{
		get
		{
			return bubbleDisplaySeconds;
		}
		set
		{
			bubbleDisplaySeconds = Math.Max(1f, Math.Min(30f, value));
		}
	}

	public static float ReplyBubbleGapSecondsSetting
	{
		get
		{
			return replyBubbleGapSeconds;
		}
		set
		{
			replyBubbleGapSeconds = Math.Max(0f, Math.Min(30f, value));
		}
	}

	public static float SummaryWriteGapSecondsSetting
	{
		get
		{
			return summaryWriteGapSeconds;
		}
		set
		{
			summaryWriteGapSeconds = Math.Max(0f, Math.Min(30f, value));
		}
	}

	public static float WindowFrameAlphaSetting
	{
		get
		{
			return windowFrameAlpha;
		}
		set
		{
			windowFrameAlpha = ClampWindowFrameAlpha(value);
		}
	}

	public static string ConfigFingerprint()
	{
		return showDebugWindow.ToString() + "|" + showFullPrompt.ToString() + "|" + showRawAiOutput.ToString() + "|" + showSummaryBubble.ToString() + "|" + fontSize.ToString(CultureInfo.InvariantCulture) + "|" + windowWidth.ToString("0.###", CultureInfo.InvariantCulture) + "|" + windowHeight.ToString("0.###", CultureInfo.InvariantCulture) + "|" + windowFrameAlpha.ToString("0.###", CultureInfo.InvariantCulture) + "|" + maxChatRounds.ToString(CultureInfo.InvariantCulture) + "|" + debugChatRoundGap.ToString(CultureInfo.InvariantCulture) + "|" + activeProvider + "|" + deepSeekModel + "|" + deepSeekApiKey + "|" + mimoPlanModel + "|" + mimoPlanApiKey + "|" + mimoPlanBaseUrl + "|" + mimoTokenModel + "|" + mimoTokenApiKey + "|" + apiTimeoutMs.ToString(CultureInfo.InvariantCulture) + "|" + userPromptPrefix + "|" + memoryReferenceChancePercent.ToString(CultureInfo.InvariantCulture) + "|" + memoryReferenceCount.ToString(CultureInfo.InvariantCulture) + "|" + minDialogueRounds.ToString(CultureInfo.InvariantCulture) + "|" + maxDialogueRounds.ToString(CultureInfo.InvariantCulture) + "|" + minDialogueWords.ToString(CultureInfo.InvariantCulture) + "|" + maxDialogueWords.ToString(CultureInfo.InvariantCulture) + "|" + minSummaryWords.ToString(CultureInfo.InvariantCulture) + "|" + maxSummaryWords.ToString(CultureInfo.InvariantCulture) + "|" + commandEventWords.ToString(CultureInfo.InvariantCulture) + "|" + nearbyRadius.ToString(CultureInfo.InvariantCulture) + "|" + bubbleDisplaySeconds.ToString("0.###", CultureInfo.InvariantCulture) + "|" + replyBubbleGapSeconds.ToString("0.###", CultureInfo.InvariantCulture) + "|" + dialogueLineInterval.ToString("0.###", CultureInfo.InvariantCulture) + "|" + summaryWriteGapSeconds.ToString("0.###", CultureInfo.InvariantCulture) + "|" + aiTriggerCooldownSeconds.ToString("0.###", CultureInfo.InvariantCulture);
	}

	public static void OnInit()
	{
		if (initialized)
		{
			return;
		}
		initialized = true;
		InitPaths();
		InitLog();
		LoadConfig();
		try
		{
			EnsureHarmony();
			PatchMethod("XiaWorld.Npc", "AddMemery", "NpcAddMemeryPrefix", null);
			PatchMethod("GameMain", "Update", "GameMainUpdatePrefix", "GameMainUpdatePostfix");
			PatchMethod("GameMain", "OnDestroy", null, "GameMainOnDestroyPostfix");
			if (!ActiveBubblesTemporarilyDisabled)
			{
				PatchOptionalMethod("XiaWorld.UILogicMode_IndividualCommand", "Apply2Thing", null, "IndividualCommandApply2ThingPostfix");
			}
			PatchAllMethods("Wnd_DialogboxWindow", "Get", "DialogboxGetPrefix", null);
			ThreadPool.QueueUserWorkItem(delegate
			{
				PreloadStaticPromptMappings();
			});
			Log("AICharacterMemoryDialogue loaded; ordinary memory only; special events untouched");
		}
		catch (Exception ex)
		{
			LogError("init failed: " + RealExceptionMessage(ex));
		}
	}

	private static void PreloadStaticPromptMappings()
	{
		try { EnsureProfileMappingsLoaded(); }
		catch (Exception ex) { LogError("PROFILE_MAPPING preload failed: " + RealExceptionMessage(ex)); }
	}

	public static void IndividualCommandApply2ThingPostfix(object __instance, int key, object t)
	{
		try
		{
			if (ActiveBubblesTemporarilyDisabled || __instance == null)
			{
				return;
			}
			object npc = GetFieldOrProperty(__instance, "BindThing");
			if (npc == null || !CanDialogueWithNpc(npc) || IsDeadOrDyingNpc(npc))
			{
				return;
			}
			string commandType = NormalizeInlineText(FirstNonEmpty(
				Convert.ToString(GetFieldOrProperty(__instance, "Type"), CultureInfo.InvariantCulture),
				Convert.ToString(GetFieldOrProperty(__instance, "CommandType"), CultureInfo.InvariantCulture),
				Convert.ToString(GetFieldOrProperty(__instance, "CmdType"), CultureInfo.InvariantCulture),
				__instance.GetType().FullName,
				__instance.GetType().Name));
			Log("COMMAND_EVENT_APPLY source=IndividualCommand.Apply2Thing; npc=" + SafeLine(GetNpcName(npc)) + "; type=" + SafeLine(commandType) + "; target=" + SafeLine(GetCleanDisplayText(t)));
			string eventKind = CommandEventKindFromIndividualType(commandType);
			if (string.IsNullOrEmpty(eventKind))
			{
				return;
			}
			object target = ResolveIndividualCommandTarget(__instance, t, eventKind, key, npc);
			if (SameText(eventKind, "CombatAttack"))
			{
				target = ResolveFightTargetThing(target);
			}
			string targetName = NormalizeInlineText(GetCleanDisplayText(target));
			if (string.IsNullOrEmpty(targetName))
			{
				targetName = NormalizeInlineText(GetCleanDisplayText(t));
			}
			if (string.IsNullOrEmpty(targetName) || IsCommandTypeName(targetName))
			{
				Log("COMMAND_EVENT_SKIP npc=" + SafeLine(GetNpcName(npc)) + "; kind=" + SafeLine(eventKind) + "; source=IndividualCommand.Apply2Thing/" + SafeLine(commandType) + "; reason=missing-object");
				return;
			}
			string eventText = BuildCommandEventText(eventKind, targetName);
			if (string.IsNullOrEmpty(eventText))
			{
				Log("COMMAND_EVENT_SKIP npc=" + SafeLine(GetNpcName(npc)) + "; kind=" + SafeLine(eventKind) + "; source=IndividualCommand.Apply2Thing/" + SafeLine(commandType) + "; reason=missing-event-text");
				return;
			}
			SubmitCommandEventRequest(new CommandEventRequest
			{
				Npc = npc,
				Target = target,
				EventKind = eventKind,
				EventText = eventText,
				Source = "IndividualCommand.Apply2Thing/" + commandType,
				ObjectId = BuildCommandEventObjectId(target, targetName),
				RequireGameClockAdvance = true
			});
		}
		catch (Exception ex)
		{
			LogError("IndividualCommandApply2ThingPostfix failed: " + RealExceptionMessage(ex));
		}
	}

	public static void OnGameSessionLoaded()
	{
		int mapSignature;
		ActivateGameSession("OnAfterLoad", IsGameWorldReady(out mapSignature) ? mapSignature : 0);
	}

	private static void SubmitCommandEventRequest(CommandEventRequest request)
	{
		if (request == null)
		{
			return;
		}
		object npc = request.Npc;
		object target = request.Target;
		string eventKind = request.EventKind ?? "";
		string eventText = request.EventText ?? "";
		string source = request.Source ?? "";
		if (string.IsNullOrEmpty(eventKind) || string.IsNullOrEmpty(eventText))
		{
			Log("COMMAND_EVENT_SKIP kind=" + SafeLine(eventKind) + "; source=" + SafeLine(source) + "; reason=empty-event");
			return;
		}
		if (npc == null || !CanDialogueWithNpc(npc) || IsDeadOrDyingNpc(npc))
		{
			return;
		}
		int npcKey = GetNpcKey(npc);
		if (npcKey == 0)
		{
			return;
		}
		string objectId = FirstNonEmpty(request.ObjectId, BuildCommandEventObjectId(target, ""), GetDefinitionId(GetThingDefinition(target)), GetDefinitionId(target), GetDisplayName(target));
		Log("COMMAND_EVENT_SUBMIT npc=" + SafeLine(GetNpcName(npc)) + "; kind=" + SafeLine(eventKind) + "; source=" + SafeLine(source) + "; objectId=" + SafeLine(objectId) + "; requireAdvance=" + request.RequireGameClockAdvance.ToString() + "; event=" + SafeLine(eventText));
		if (request.RequireGameClockAdvance)
		{
			if (!TryEnterActiveCommandEvent(npcKey, eventKind, objectId))
			{
				Log("COMMAND_EVENT_SKIP npc=" + SafeLine(GetNpcName(npc)) + "; kind=" + SafeLine(eventKind) + "; source=" + SafeLine(source) + "; reason=dedupe");
				return;
			}
			RememberPendingCommandEvent(npcKey, request);
			return;
		}
		if (IsGamePausedByKnownState() || !IsCommandEventWorldReadyToSend())
		{
			RememberPendingCommandEvent(npcKey, request);
			return;
		}
		if (!TryEnterActiveCommandEvent(npcKey, eventKind, objectId))
		{
			return;
		}
		StartCommandEventPromptAndDraft(npc, target, eventKind, eventText, source);
	}

	private static void RememberPendingCommandEvent(int npcKey, CommandEventRequest request)
	{
		lock (PendingCommandEventLock)
		{
			PendingCommandEventsWhilePaused[npcKey] = new PendingCommandEvent
			{
				Npc = request.Npc,
				Target = request.Target,
				EventKind = request.EventKind ?? "",
				EventText = request.EventText ?? "",
				Source = request.Source ?? "",
				CreatedGameClock = GetGameClockSeconds(),
				RequireGameClockAdvance = request.RequireGameClockAdvance
			};
		}
		Log("COMMAND_EVENT_STORED npc=" + SafeLine(GetNpcName(request.Npc)) + "; kind=" + SafeLine(request.EventKind) + "; source=" + SafeLine(request.Source) + "; requireAdvance=" + request.RequireGameClockAdvance.ToString() + "; clock=" + GetGameClockSeconds().ToString("0.###", CultureInfo.InvariantCulture));
	}

	private static bool IsCommandEventWorldReadyToSend()
	{
		if (dialoguePlayClock <= 0f)
		{
			return !IsGamePausedByKnownState();
		}
		return dialoguePlaybackCanProcessFrame && !IsGamePausedByKnownState();
	}

	private static void FlushPausedCommandEventsIfReady()
	{
		if (!IsCommandEventWorldReadyToSend())
		{
			return;
		}
		double flushClock = GetGameClockSeconds();
		List<PendingCommandEvent> events = null;
		lock (PendingCommandEventLock)
		{
			if (PendingCommandEventsWhilePaused.Count == 0)
			{
				return;
			}
			events = new List<PendingCommandEvent>(PendingCommandEventsWhilePaused.Values);
			PendingCommandEventsWhilePaused.Clear();
		}
		foreach (PendingCommandEvent evt in events)
		{
			if (evt == null || evt.Npc == null || !CanDialogueWithNpc(evt.Npc) || IsDeadOrDyingNpc(evt.Npc))
			{
				continue;
			}
			if (evt.RequireGameClockAdvance && !HasGameClockAdvancedSince(evt.CreatedGameClock))
			{
				int npcKey = GetNpcKey(evt.Npc);
				if (npcKey != 0)
				{
					lock (PendingCommandEventLock)
					{
						PendingCommandEventsWhilePaused[npcKey] = evt;
					}
				}
				Log("COMMAND_EVENT_WAIT npc=" + SafeLine(GetNpcName(evt.Npc)) + "; kind=" + SafeLine(evt.EventKind) + "; source=" + SafeLine(evt.Source) + "; oldClock=" + evt.CreatedGameClock.ToString("0.###", CultureInfo.InvariantCulture) + "; nowClock=" + flushClock.ToString("0.###", CultureInfo.InvariantCulture));
				continue;
			}
			Log("COMMAND_EVENT_FLUSH npc=" + SafeLine(GetNpcName(evt.Npc)) + "; kind=" + SafeLine(evt.EventKind) + "; source=" + SafeLine(evt.Source) + "; oldClock=" + evt.CreatedGameClock.ToString("0.###", CultureInfo.InvariantCulture) + "; nowClock=" + flushClock.ToString("0.###", CultureInfo.InvariantCulture));
			StartCommandEventPromptAndDraft(evt.Npc, evt.Target, evt.EventKind, evt.EventText, evt.Source + "/resume");
		}
	}

	private static bool HasGameClockAdvancedSince(double oldClock)
	{
		if (oldClock <= 0.0)
		{
			return !IsGamePausedByKnownState();
		}
		double now = GetGameClockSeconds();
		return now > oldClock + 0.001;
	}

	private static bool TryEnterActiveCommandEvent(int npcKey, string eventKind, string objectId)
	{
		if (npcKey == 0)
		{
			return false;
		}
		string keyText = npcKey.ToString(CultureInfo.InvariantCulture) + "|" + (eventKind ?? "") + "|" + (objectId ?? "");
		int key = StableHash(keyText);
		float now = Time.realtimeSinceStartup;
		float until;
		if (ActiveCommandEventCooldowns.TryGetValue(key, out until) && now < until)
		{
			return false;
		}
		float cooldownSeconds = SameText(eventKind, "CombatAttack") ? 1.2f : 1.2f;
		ActiveCommandEventCooldowns[key] = now + cooldownSeconds;
		if (ActiveCommandEventCooldowns.Count > 256)
		{
			PruneActiveCommandEventCooldowns(now);
		}
		return true;
	}

	private static string BuildCommandEventObjectId(object target, string fallbackName)
	{
		if (target == null)
		{
			return NormalizeInlineText(fallbackName);
		}
		if (IsNpcLikeObject(target))
		{
			int relationId = GetNpcRelationId(target);
			int npcKey = GetNpcKey(target);
			return FirstNonEmpty(
				relationId != 0 ? ("npc:" + relationId.ToString(CultureInfo.InvariantCulture)) : "",
				npcKey != 0 ? ("npcKey:" + npcKey.ToString(CultureInfo.InvariantCulture)) : "",
				"npcName:" + GetNpcName(target),
				NormalizeInlineText(fallbackName));
		}
		int mapKey = GetMapGridKey(target);
		return FirstNonEmpty(
			mapKey != 0 ? ("grid:" + mapKey.ToString(CultureInfo.InvariantCulture)) : "",
			GetDefinitionId(target),
			GetDefinitionId(GetThingDefinition(target)),
			GetDisplayName(target),
			NormalizeInlineText(fallbackName));
	}

	private static void PruneActiveCommandEventCooldowns(float now)
	{
		List<int> expired = new List<int>();
		foreach (KeyValuePair<int, float> pair in ActiveCommandEventCooldowns)
		{
			if (pair.Value <= now)
			{
				expired.Add(pair.Key);
			}
		}
		foreach (int key in expired)
		{
			ActiveCommandEventCooldowns.Remove(key);
		}
		if (ActiveCommandEventCooldowns.Count <= 256)
		{
			return;
		}
		ActiveCommandEventCooldowns.Clear();
	}

	private static int StableHash(string text)
	{
		unchecked
		{
			int hash = 23;
			text = text ?? "";
			for (int i = 0; i < text.Length; i++)
			{
				hash = hash * 31 + text[i];
			}
			return hash;
		}
	}

	private static string CommandEventKindFromIndividualType(string commandType)
	{
		if (string.IsNullOrEmpty(commandType))
		{
			return "";
		}
		if (SameText(commandType, "Attack") || SameText(commandType, "MulAttack") || SameText(commandType, "RPG_QuickAtkNpc"))
		{
			return "CombatAttack";
		}
		if (SameText(commandType, "EatItem") || SameText(commandType, "DevourItem") || SameText(commandType, "EatMatItem") || SameText(commandType, "EatBlockItem") || SameText(commandType, "JGTunShi"))
		{
			return "EatItem";
		}
		if (SameText(commandType, "EquipItem"))
		{
			return "EquipItem";
		}
		if (SameText(commandType, "RobItem"))
		{
			return "TakeItem";
		}
		if (SameText(commandType, "SYS_MoveItem") || SameText(commandType, "ShelfMove") || SameText(commandType, "ShelfMoveMul"))
		{
			return "MoveItem";
		}
		return "";
	}

	private static object ResolveIndividualCommandTarget(object commandMode, object appliedThing, string eventKind, int key, object npc)
	{
		if (SameText(eventKind, "CombatAttack"))
		{
			object attackTarget = ResolveAttackCommandTarget(key, npc);
			if (attackTarget != null)
			{
				return attackTarget;
			}
		}
		object target = FirstNonNull(
			IsUnitySelectionObject(appliedThing) ? null : appliedThing,
			GetFieldOrProperty(commandMode, "Target"),
			GetFieldOrProperty(commandMode, "target"),
			GetFieldOrProperty(commandMode, "SelectObj"));
		if (IsUnitySelectionObject(target))
		{
			target = null;
		}
		return target;
	}

	private static object ResolveAttackCommandTarget(int key, object npc)
	{
		object mapThings = GetMapThingsInstance();
		object target = FirstNonNull(
			Invoke(mapThings, "GetAttackTargetByKey", key, npc),
			GetAttackTargetUnderMouse(npc),
			GetThingAtGridForAttack(key));
		if (target != null)
		{
			Log("COMMAND_EVENT_ATTACK_TARGET key=" + key.ToString(CultureInfo.InvariantCulture) + "; target=" + SafeLine(GetCleanDisplayText(target)) + "; type=" + SafeLine(target.GetType().FullName));
		}
		return target;
	}

	private static object GetAttackTargetUnderMouse(object npc)
	{
		try
		{
			object worldLayer = FirstNonNull(GetFieldOrProperty(TypeByName("UI_WorldLayer"), "Instance"), GetFieldOrProperty(TypeByName("UI_WorldLayer"), "instance"));
			object mousePos = FirstNonNull(Invoke(worldLayer, "get_MousePostion"), Invoke(worldLayer, "get_MousePosition"), GetFieldOrProperty(worldLayer, "MousePostion"), GetFieldOrProperty(worldLayer, "MousePosition"));
			if (mousePos == null)
			{
				return null;
			}
			return Invoke(TypeByName("XiaWorld.GameUlt"), "GetAttackTargetByPos", mousePos, npc, true);
		}
		catch (Exception ex)
		{
			LogError("GetAttackTargetUnderMouse failed: " + RealExceptionMessage(ex));
			return null;
		}
	}

	private static object GetThingAtGridForAttack(int key)
	{
		object mapThings = GetMapThingsInstance();
		object things = Invoke(mapThings, "GetThingsAtGrid", key);
		IEnumerable enumerable = things as IEnumerable;
		if (enumerable == null || things is string)
		{
			return null;
		}
		foreach (object item in enumerable)
		{
			if (item != null && !IsUnitySelectionObject(item) && !IsNpcLikeObject(item))
			{
				return item;
			}
		}
		return null;
	}

	private static bool IsUnitySelectionObject(object value)
	{
		if (value == null)
		{
			return false;
		}
		string typeName = value.GetType().FullName ?? "";
		string name = GetCleanDisplayText(value);
		return typeName.IndexOf("UnityEngine.GameObject", StringComparison.OrdinalIgnoreCase) >= 0
			&& name.IndexOf("SelectObj", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	private static bool IsIndividualCommandPaused(object commandMode)
	{
		if (commandMode != null)
		{
			object value = FirstNonNull(
				GetFieldOrProperty(commandMode, "pausing"),
				GetFieldOrProperty(commandMode, "Pause"),
				GetFieldOrProperty(commandMode, "Paused"),
				GetFieldOrProperty(commandMode, "IsPaused"));
			if (value != null && TryConvertBool(value, out var paused))
			{
				return paused;
			}
		}
		return IsGamePausedByKnownState();
	}

	private static bool IsCommandTypeName(string text)
	{
		text = NormalizeInlineText(text);
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		return text.IndexOf("Command", StringComparison.OrdinalIgnoreCase) >= 0
			|| SameText(text, "Carry")
			|| SameText(text, "MoveThingTo")
			|| SameText(text, "EatItem")
			|| SameText(text, "EquipItem")
			|| SameText(text, "RobItem")
			|| SameText(text, "StudyThing")
			|| SameText(text, "SYS_MoveItem")
			|| SameText(text, "Attack");
	}

	private static string BuildCommandEventText(string eventKind, string itemName)
	{
		itemName = NormalizeInlineText(itemName);
		if (string.IsNullOrEmpty(itemName) || IsCommandTypeName(itemName))
		{
			return "";
		}
		if (SameText(eventKind, "CombatAttack"))
		{
			return "攻击" + itemName;
		}
		if (SameText(eventKind, "EatItem"))
		{
			return "服用或使用" + itemName;
		}
		if (SameText(eventKind, "EatFood"))
		{
			return "吃" + itemName;
		}
		if (SameText(eventKind, "EquipItem"))
		{
			return "装备" + itemName;
		}
		if (SameText(eventKind, "StudyThing"))
		{
			return "研习" + itemName;
		}
		if (SameText(eventKind, "MoveItem"))
		{
			return "搬运" + itemName;
		}
		if (SameText(eventKind, "TakeItem"))
		{
			return "拿取" + itemName;
		}
		return "";
	}

	private static object ResolveCommandItem(object command)
	{
		if (command == null)
		{
			return null;
		}
		object item = FirstNonNull(
			GetFieldOrProperty(command, "item"),
			GetFieldOrProperty(command, "Item"),
			GetFieldOrProperty(command, "moveItem"),
			GetFieldOrProperty(command, "MoveItem"),
			GetFieldOrProperty(command, "thing"),
			GetFieldOrProperty(command, "Thing"),
			GetFieldOrProperty(command, "Target"),
			GetFieldOrProperty(command, "target"),
			ResolveCommandItem(GetFieldOrProperty(command, "cmd")),
			ResolveCommandItem(GetFieldOrProperty(command, "CMD")));
		if (item != null)
		{
			return item;
		}
		object itemId = FirstNonNull(
			GetFieldOrProperty(command, "ItemId"),
			GetFieldOrProperty(command, "ItemID"),
			GetFieldOrProperty(command, "itemId"),
			GetFieldOrProperty(command, "TargetID"),
			GetFieldOrProperty(command, "TargetId"),
			GetFieldOrProperty(command, "targetId"),
			GetFieldOrProperty(command, "thingId"),
			GetFieldOrProperty(command, "ThingId"),
			GetFieldOrProperty(command, "STargetId"),
			GetFieldOrProperty(command, "STargetID"),
			GetFieldOrProperty(command, "LinkCMD"));
		object thingMgr = GetThingMgrInstance();
		return FirstNonNull(
			Invoke(thingMgr, "GetThing", itemId),
			Invoke(thingMgr, "FindThing", itemId),
			Invoke(thingMgr, "GetItem", itemId),
			Invoke(command, "GetItem"));
	}

	private static bool IsConsumableTestContext(ReadableEventContext context)
	{
		if (context == null)
		{
			return false;
		}
		string text = (context.WorkText ?? "") + "|" + (context.Summary ?? "");
		return ContainsIgnoreCase(text, "吃") || ContainsIgnoreCase(text, "饮") || ContainsIgnoreCase(text, "服用");
	}

	private static void TryTriggerOneShotActiveBubble(OneShotActiveBubbleEvent evt, string source)
	{
		if (ActiveBubblesTemporarilyDisabled)
		{
			return;
		}
		if (evt == null || evt.Speaker == null || !CanDialogueWithNpc(evt.Speaker))
		{
			return;
		}
		string text = evt.Text ?? "";
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		string mode = ShowBubbleOnlyNoMemory(evt.Speaker, text, 9);
		Log("ACTIVE_BUBBLE kind=" + SafeLine(evt.Kind) + "; group=" + SafeLine(evt.CooldownGroup) + "; source=" + SafeLine(source) + "; mode=" + SafeLine(mode) + "; speaker=" + SafeLine(GetNpcName(evt.Speaker)) + "; target=" + SafeLine(GetDisplayName(evt.Target)) + "; text=" + SafeLine(text));
	}

	private static object GetFightBodyTargetThing(object fightBody)
	{
		if (fightBody == null)
		{
			return null;
		}
		return FirstNonNull(GetFieldOrProperty(fightBody, "Npc"), GetFieldOrProperty(fightBody, "BindThing"), GetFieldOrProperty(fightBody, "OwnerNpc"), GetFieldOrProperty(fightBody, "Owner"), GetFieldOrProperty(fightBody, "Target"));
	}

	private static object ResolveFightTargetThing(object target)
	{
		if (target == null)
		{
			return null;
		}
		object unwrapped = GetFightBodyTargetThing(target);
		return unwrapped ?? target;
	}

	private static void StartCommandEventPromptAndDraft(object npc, object target, string eventKind, string eventText, string source)
	{
		int sessionGeneration = runtimeSessionGeneration;
		string npcName = GetNpcName(npc);
		Log("COMMAND_EVENT_START_AI npc=" + SafeLine(npcName) + "; kind=" + SafeLine(eventKind) + "; source=" + SafeLine(source) + "; event=" + SafeLine(eventText));
		int debugId = AddDebug("事件发言 " + npcName, "", "", "", "等待捕获");
		EnqueuePromptCapture(delegate
		{
			StartCommandEventPromptAndDraftNow(npc, target, eventKind, eventText, source, sessionGeneration, npcName, debugId);
		});
	}

	private static void StartCommandEventPromptAndDraftNow(object npc, object target, string eventKind, string eventText, string source, int sessionGeneration, string npcName, int debugId)
	{
		if (!IsCurrentRuntimeSession(sessionGeneration) || npc == null)
		{
			return;
		}
		UpdateDebugPromptAndStatus(debugId, null, "读取事件资料中");
		CommandEventPromptData data;
		try
		{
			data = CaptureCommandEventPromptData(npc, target, eventKind, eventText);
		}
		catch (Exception ex)
		{
			LogError("COMMAND_EVENT_CAPTURE_FAILED source=" + SafeLine(source) + "; npc=" + SafeLine(npcName) + "; error=" + RealExceptionMessage(ex));
			UpdateDebug(debugId, "", FormatRecordLine("系统", "读取事件资料失败，已跳过本次事件发言。"), "捕获失败");
			return;
		}
		ThreadPool.QueueUserWorkItem(delegate
		{
			try
			{
				if (!IsCurrentRuntimeSession(sessionGeneration))
				{
					return;
				}
				if (DebugModeSetting)
				{
					UpdateDebugPromptAndStatus(debugId, null, "编写事件提示词中");
				}
				string prompt = ApplyUserPromptPrefix(BuildCommandEventPrompt(data));
				LogFullPromptIfEnabled("command-event", npcName, "", prompt);
				if (DebugModeSetting)
				{
					UpdateDebugPromptAndStatus(debugId, prompt, "提示词编写完成，等待发送");
				}
				string output = CallAi("你是修仙模拟游戏角色即时气泡写作助手。", prompt, 90);
				if (!IsCurrentRuntimeSession(sessionGeneration))
				{
					Log("AI_RESULT_DISCARDED reason=session-changed; type=command-event; npc=" + SafeLine(npcName));
					return;
				}
				if (string.IsNullOrEmpty(output))
				{
					UpdateDebug(debugId, "", ApiFailureText(), "AI 失败，未显示");
					return;
				}
				string line = LimitCommandEventLine(ParseCommandEventLine(output));
				if (string.IsNullOrEmpty(line))
				{
					UpdateDebug(debugId, DebugModeSetting ? output : "", FormatRecordLine("系统", "AI输出格式异常，未显示。"), "AI 失败，未显示");
					return;
				}
				if (DebugModeSetting)
				{
					UpdateDebug(debugId, output, FormatRecordLine(npcName, line), "事件发言气泡");
				}
				else
				{
					UpdateDebug(debugId, "", FormatRecordLine(npcName, line), "事件发言气泡");
				}
				EnqueuePromptCapture(delegate
				{
					ShowCommandEventBubble(npc, target, eventKind, line, source);
				});
			}
			catch (Exception ex)
			{
				LogError("COMMAND_EVENT_AI_FAILED source=" + SafeLine(source) + "; npc=" + SafeLine(npcName) + "; error=" + RealExceptionMessage(ex));
			}
		});
	}

	private static CommandEventPromptData CaptureCommandEventPromptData(object npc, object target, string eventKind, string eventText)
	{
		return new CommandEventPromptData
		{
			Npc = npc,
			Target = target,
			EventKind = eventKind ?? "",
			EventText = eventText ?? "",
			NpcName = GetNpcName(npc),
			NpcLabel = FormatNpcPromptName(npc, includeHumanRace: false),
			Identity = CollectIdentityProfile(npc),
			Stage = CollectGongStage(npc),
			GongName = CollectGongName(npc),
			CombatFabao = SameText(eventKind, "CombatAttack") ? CollectEquippedAttackFabaoNames(npc) : "",
			Mood = CollectSignificantMoodLabels(npc),
			Health = CollectHealthSummary(npc),
			Time = CollectTimeContext(),
			Season = CollectSeasonContext(),
			TargetName = GetDisplayName(target),
			TargetText = FormatCommandEventTargetText(npc, target),
			TargetRelationText = FormatCommandEventTargetRelationText(npc, target, eventKind)
		};
	}

	private static string FormatCommandEventTargetText(object speaker, object target)
	{
		if (target == null)
		{
			return "";
		}
		if (IsNpcLikeObject(target))
		{
			StringBuilder builder = new StringBuilder();
			AppendMdLine(builder, "目标角色", FormatNpcPromptName(target, includeHumanRace: false));
			NpcReferenceStatus referenceStatus = CollectNpcReferenceStatus(target, null, null);
			AppendIdentityLines(builder, CollectIdentityProfile(target));
			AppendMdLine(builder, "目标关系", FormatCommandEventTargetRelationText(speaker, target, "CombatAttack"));
			AppendMdLine(builder, "境界", CollectGongStage(target));
			AppendMdLine(builder, "健康伤病", CollectHealthSummary(target));
			return builder.ToString().Trim();
		}
		return FormatRelatedObjectForPrompt(target, GetCleanDisplayText(target));
	}

	private static string FormatCommandEventTargetRelationText(object speaker, object target, string eventKind)
	{
		if (!SameText(eventKind, "CombatAttack") || !IsNpcLikeObject(target))
		{
			return "";
		}
		NpcReferenceStatus targetStatus = CollectNpcReferenceStatus(target, speaker, null);
		if (targetStatus == null)
		{
			return "";
		}
		string speakerName = GetNpcName(speaker);
		string targetName = GetNpcName(target);
		NpcReferenceStatus speakerStatus = CollectNpcReferenceStatus(speaker, null, null);
		if (speakerStatus != null && speakerStatus.IsPlayerSectMember && targetStatus.IsPlayerSectMember)
		{
			return targetName + "与" + speakerName + "同属玩家门派";
		}
		if (targetStatus.IsPlayerSectMember)
		{
			return targetName + "是玩家门派成员";
		}
		if (targetStatus.Role == NpcWorldRole.SubmittedExternal || targetStatus.IsFriendlyExternal)
		{
			return targetName + "与玩家门派关系友好或臣服";
		}
		if (targetStatus.IsAttacker)
		{
			return targetName + "是正在进攻玩家门派的敌人";
		}
		if (targetStatus.Role == NpcWorldRole.HostileExternal)
		{
			return targetName + "所属势力与玩家门派关系紧张";
		}
		return FormatNpcReferenceForEventPrompt(targetStatus);
	}

	private static string FormatNpcReferenceForEventPrompt(NpcReferenceStatus status)
	{
		if (status == null)
		{
			return "";
		}
		List<string> parts = new List<string>();
		AddDistinctPromptPart(parts, status.RoleLabel);
		AddDistinctPromptPart(parts, status.Affiliation);
		if (status.IsAttacker)
		{
			AddDistinctPromptPart(parts, status.Intent);
			AddDistinctPromptPart(parts, status.AttackReason);
		}
		return string.Join("；", parts.ToArray());
	}

	private static void AddDistinctPromptPart(List<string> parts, string value)
	{
		if (parts == null)
		{
			return;
		}
		value = NormalizeInlineText(value);
		if (string.IsNullOrEmpty(value))
		{
			return;
		}
		foreach (string existing in parts)
		{
			if (SameText(NormalizeInlineText(existing), value))
			{
				return;
			}
		}
		parts.Add(value);
	}

	private static string BuildCommandEventPrompt(CommandEventPromptData data)
	{
		if (data == null)
		{
			return "";
		}
		StringBuilder builder = new StringBuilder();
		builder.AppendLine("# 场景信息");
		AppendMdLine(builder, "时辰", data.Time);
		AppendMdLine(builder, "季节", data.Season);
		builder.AppendLine();
		builder.AppendLine("# 说话角色：" + data.NpcName);
		AppendIdentityLines(builder, data.Identity);
		AppendMdLine(builder, "境界", data.Stage);
		AppendMdLine(builder, "功法", NormalizeGongNameForStage(data.Stage, data.GongName));
		AppendMdLine(builder, "当前法宝", data.CombatFabao);
		AppendMoodLines(builder, data.Mood);
		AppendMdLine(builder, "健康伤病", data.Health);
		if (!string.IsNullOrEmpty(data.TargetText))
		{
			builder.AppendLine();
			builder.AppendLine("# 相关对象");
			builder.AppendLine(data.TargetText);
		}
		builder.AppendLine();
		builder.AppendLine("# 写作要求");
		builder.AppendLine(BuildCommandEventWritingRequirement(data));
		return builder.ToString();
	}

	private static string BuildCommandEventSituationLine(CommandEventPromptData data)
	{
		if (data == null)
		{
			return "";
		}
		string eventText = NormalizeInlineText(data.EventText);
		string actorName = NormalizeInlineText(FirstNonEmpty(data.NpcName, "这个角色"));
		string targetName = NormalizeInlineText(FirstNonEmpty(data.TargetName, GetDisplayName(data.Target)));
		string relation = NormalizeInlineText(data.TargetRelationText);
		if (SameText(data.EventKind, "CombatAttack") && !string.IsNullOrEmpty(targetName))
		{
			if (relation.IndexOf("同属玩家门派", StringComparison.Ordinal) >= 0)
			{
				return actorName + "准备攻击同门派角色" + targetName;
			}
			if (relation.IndexOf("正在进攻玩家门派的敌人", StringComparison.Ordinal) >= 0)
			{
				return actorName + "准备攻击正在进攻玩家门派的敌人" + targetName;
			}
			if (relation.IndexOf("玩家门派成员", StringComparison.Ordinal) >= 0)
			{
				return actorName + "准备攻击玩家门派成员" + targetName;
			}
		}
		return string.IsNullOrEmpty(eventText) ? "" : (actorName + "准备" + eventText);
	}

	private static string BuildCommandEventWritingRequirement(CommandEventPromptData data)
	{
		if (data == null || string.IsNullOrEmpty(NormalizeInlineText(data.EventText)))
		{
			return "";
		}
		string words = commandEventWords.ToString(CultureInfo.InvariantCulture);
		string actorName = NormalizeInlineText(FirstNonEmpty(data.NpcName, "这个角色"));
		string situation = BuildCommandEventSituationLine(data);
		return "请扮演" + actorName + "，" + situation + "，写一句他此刻会自然说出的话，约" + words + "字。内容可以结合角色身份、心情、相关对象信息、目标关系或当前法宝。只输出这句话本身。";
	}

	private static string ParseCommandEventLine(string output)
	{
		string text = ParseMonologueLine(output);
		if (!string.IsNullOrEmpty(text))
		{
			return text;
		}
		return NormalizeAiOutput(output);
	}

	private static string LimitCommandEventLine(string line)
	{
		line = NormalizeAiOutput(line);
		if (string.IsNullOrEmpty(line))
		{
			return "";
		}
		return TrimToLength(line, Math.Max(12, commandEventWords * 2));
	}

	private static void ShowCommandEventBubble(object npc, object target, string eventKind, string line, string source)
	{
		try
		{
			TryTriggerOneShotActiveBubble(new OneShotActiveBubbleEvent
			{
				Kind = eventKind,
				Speaker = npc,
				Target = target,
				Text = line,
				CooldownGroup = "CommandEvent"
			}, source);
		}
		catch (Exception ex)
		{
			LogError("ShowCommandEventBubble failed: " + RealExceptionMessage(ex));
		}
	}

	private static string ResolveBackStoryDescription(string id)
	{
		if (string.IsNullOrEmpty(id) || id == "0")
		{
			return "";
		}
		object def = ResolveBackStoryDef(id);
		string text = FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(def, "Desc"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(def, "Description"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(def, "Text"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(def, "Content"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(def, "Info"), CultureInfo.InvariantCulture),
			Convert.ToString(Invoke(def, "GetDesc"), CultureInfo.InvariantCulture),
			Convert.ToString(Invoke(def, "GetDescription"), CultureInfo.InvariantCulture));
		text = NormalizeInlineText(DecodeBasicXmlEntities(text));
		return IsUnhelpfulBackStoryDescription(text) ? "" : text;
	}

	private static object ResolveBackStoryDef(string id)
	{
		object mgr = FirstNonNull(GetFieldOrProperty(GetNpcMgrInstance(), "BackStoryMgr"), GetFieldOrProperty(GetNpcMgrInstance(), "BackstoryMgr"), GetFieldOrProperty(GetNpcMgrInstance(), "StoryMgr"));
		int intId = ParseIntInvariant(id);
		return FirstNonNull(Invoke(mgr, "GetDef", id), Invoke(mgr, "GetDef", intId), Invoke(mgr, "GetBackStory", intId), Invoke(mgr, "GetStory", intId));
	}

	private static bool IsUnhelpfulBackStoryDescription(string text)
	{
		text = NormalizeInlineText(text);
		if (string.IsNullOrEmpty(text))
		{
			return true;
		}
		if (text == "Desc." || text == "Desc" || text == "Description" || text == "Text" || text == "Content")
		{
			return true;
		}
		return text.IndexOf("XiaWorld.", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("System.", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	private static int ParseIntInvariant(string value)
	{
		if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
		{
			return result;
		}
		return 0;
	}

	private static string ExtractStageFromSelfContext(string selfContext)
	{
		string text = ReadSegment(selfContext, "stage");
		if (string.IsNullOrEmpty(text))
		{
			return "凡人";
		}
		return text;
	}

	public static bool NpcAddMemeryPrefix(object __instance, ref string txt, int about)
	{
		try
		{
			if (suppressMemoryPrefix)
			{
				return true;
			}
			return false;
		}
		catch (Exception ex)
		{
			LogError("NpcAddMemeryPrefix failed: " + RealExceptionMessage(ex));
		}
		return true;
	}

	public static bool DialogboxGetPrefix()
	{
		return !suppressDialogBubblePrefix;
	}

	public static void GameMainUpdatePostfix()
	{
		float frameStart = PerfTraceNow();
		float segmentStart = frameStart;
		try
		{
			if (!gameSessionActive)
			{
				int mapSignature;
				bool worldReady = IsGameWorldReady(out mapSignature);
				RecordPerfTrace(0, "main", "InitialWorldReadyCheck", segmentStart, 8f);
				if (!worldReady)
				{
					return;
				}
				segmentStart = PerfTraceNow();
				ActivateGameSession("GameMain.Update", mapSignature);
				RecordPerfTrace(0, "main", "ActivateGameSession", segmentStart, 8f);
			}
			if (!gameSessionActive)
			{
				return;
			}
			CheckDebugWindowRecovery();
			RecordPerfTrace(0, "main", "CheckDebugWindowRecovery", segmentStart, 8f);
			float refreshStart = PerfTraceNow();
			RefreshFairyWindow();
			RecordPerfTrace(0, "main", "RefreshFairyWindow", refreshStart, 8f);
			segmentStart = PerfTraceNow();
			AdvanceDialoguePlayClock();
			RecordPerfTrace(0, "main", "AdvanceDialoguePlayClock", segmentStart, 8f);
			segmentStart = PerfTraceNow();
			FlushPausedCommandEventsIfReady();
			RecordPerfTrace(0, "main", "FlushPausedCommandEventsIfReady", segmentStart, 8f);
			segmentStart = PerfTraceNow();
			ProcessPendingPromptCapture();
			RecordPerfTrace(0, "main", "ProcessPendingPromptCapture", segmentStart, 8f);
			float triggerStart = PerfTraceNow();
			TryStartDailyDialogueByTimer();
			RecordPerfTrace(0, "main", "TryStartDailyDialogueByTimer", triggerStart, 8f);
			segmentStart = PerfTraceNow();
			bool shouldProcessPlayback = HasPendingPlayback() && dialoguePlaybackCanProcessFrame;
			RecordPerfTrace(0, "main", "CheckPendingPlayback", segmentStart, 8f, "result=" + shouldProcessPlayback.ToString());
			if (shouldProcessPlayback)
			{
				float writeStart = PerfTraceNow();
				ProcessPendingWrites();
				RecordPerfTrace(0, "main", "ProcessPendingWrites", writeStart, 8f);
				float lineStart = PerfTraceNow();
				ProcessPendingDialogueLines();
				RecordPerfTrace(0, "main", "ProcessPendingDialogueLines", lineStart, 8f);
			}
		}
		catch (Exception ex)
		{
			LogError("GameMainUpdatePostfix failed: " + RealExceptionMessage(ex));
		}
		finally
		{
			float frameMs = RecordPerfTrace(0, "main", "GameMainUpdatePostfix", frameStart, 16f);
			if (frameMs >= 16f)
			{
				DumpRecentPerfTrace("slow-frame", 0);
			}
		}
	}

	public static void GameMainOnDestroyPostfix()
	{
		gameSessionActive = false;
		activeMapSignature = 0;
		ResetRuntimeSessionState("GameMain.OnDestroy");
		CloseDebugWindow("GameMain.OnDestroy");
	}

	public static void GameMainUpdatePrefix()
	{
	}

	public static List<string> GetDebugWindowLines()
	{
		List<string> list = new List<string>();
		lock (DebugLock)
		{
			foreach (DebugEntry debugEntry in DebugEntries)
			{
				if (DebugModeSetting)
				{
					list.Add(FormatDebugHeader(debugEntry));
					list.Add("提示词:");
					list.Add(TrimToLength(debugEntry.Prompt, 3200));
					if (showRawAiOutput && !string.IsNullOrEmpty(debugEntry.AiOutput))
					{
						list.Add("AI输出:");
						list.Add(TrimToLength(debugEntry.AiOutput, 1600));
					}
				}
				if (debugEntry.Messages.Count > 0)
				{
					foreach (string message in debugEntry.Messages)
					{
						list.Add(TrimToLength(message, 1200));
					}
				}
				else if (!string.IsNullOrEmpty(debugEntry.FinalText))
				{
					list.Add(TrimToLength(debugEntry.FinalText, 1000));
				}
				if (DebugModeSetting)
				{
					list.Add("");
				}
			}
			return list;
		}
	}

	public static List<List<string>> GetDebugWindowRounds()
	{
		List<List<string>> list = new List<List<string>>();
		lock (DebugLock)
		{
			foreach (DebugEntry debugEntry in DebugEntries)
			{
				List<string> round = new List<string>();
				if (!DebugModeSetting)
				{
					if (debugEntry.Messages.Count > 0)
					{
						foreach (string message in debugEntry.Messages)
						{
							if (!string.IsNullOrEmpty(message))
							{
								round.Add(TrimToLength(message, 1200));
							}
						}
					}
					else if (!string.IsNullOrEmpty(debugEntry.FinalText))
					{
						if (ShouldShowSystemNoticeInBubbleMode(debugEntry.Status, debugEntry.FinalText) || ShouldShowAsBubbleMessage(debugEntry.Status))
						{
							round.Add(TrimToLength(debugEntry.FinalText, 1000));
						}
					}
				}
				else
				{
					round.Add(FormatDebugHeader(debugEntry));
					round.Add("提示词:");
					round.Add(TrimToLength(debugEntry.Prompt, 3200));
					if (showRawAiOutput && !string.IsNullOrEmpty(debugEntry.AiOutput))
					{
						round.Add("AI输出:");
						round.Add(TrimToLength(debugEntry.AiOutput, 1600));
					}
					if (debugEntry.Messages.Count > 0)
					{
						foreach (string message in debugEntry.Messages)
						{
							round.Add(TrimToLength(message, 1200));
						}
					}
					else if (!string.IsNullOrEmpty(debugEntry.FinalText))
					{
						round.Add(TrimToLength(debugEntry.FinalText, 1000));
					}
				}
				if (round.Count > 0)
				{
					list.Add(round);
				}
			}
		}
		return list;
	}

	public static List<ChatRoundView> GetDebugWindowRoundViews()
	{
		List<ChatRoundView> list = new List<ChatRoundView>();
		lock (DebugLock)
		{
			foreach (DebugEntry debugEntry in DebugEntries)
			{
				List<string> round = new List<string>();
				if (!DebugModeSetting)
				{
					if (debugEntry.Messages.Count > 0)
					{
						foreach (string message in debugEntry.Messages)
						{
							if (!string.IsNullOrEmpty(message))
							{
								round.Add(TrimToLength(message, 1200));
							}
						}
					}
					else if (!string.IsNullOrEmpty(debugEntry.FinalText))
					{
						if (ShouldShowSystemNoticeInBubbleMode(debugEntry.Status, debugEntry.FinalText) || ShouldShowAsBubbleMessage(debugEntry.Status))
						{
							round.Add(TrimToLength(debugEntry.FinalText, 1000));
						}
					}
				}
				else
				{
					round.Add(FormatDebugHeader(debugEntry));
					round.Add("提示词:");
					round.Add(TrimToLength(debugEntry.Prompt, 3200));
					if (showRawAiOutput && !string.IsNullOrEmpty(debugEntry.AiOutput))
					{
						round.Add("AI输出:");
						round.Add(TrimToLength(debugEntry.AiOutput, 1600));
					}
					if (debugEntry.Messages.Count > 0)
					{
						foreach (string message in debugEntry.Messages)
						{
							round.Add(TrimToLength(message, 1200));
						}
					}
					else if (!string.IsNullOrEmpty(debugEntry.FinalText))
					{
						round.Add(TrimToLength(debugEntry.FinalText, 1000));
					}
				}
				if (round.Count > 0)
				{
					list.Add(new ChatRoundView
					{
						Id = debugEntry.Id,
						Lines = round.ToArray()
					});
				}
			}
		}
		return list;
	}

	private static string FormatDebugHeader(DebugEntry entry)
	{
		if (entry == null)
		{
			return "";
		}
		string title = entry.Title ?? "";
		string status = entry.Status ?? "";
		if (string.IsNullOrEmpty(status))
		{
			return title;
		}
		if (string.IsNullOrEmpty(title))
		{
			return status;
		}
		return title + "  " + status;
	}

	private static bool ShouldShowSystemNoticeInBubbleMode(string status, string finalText)
	{
		string text = (status ?? "") + "\n" + (finalText ?? "");
		return text.IndexOf("AI 失败", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("API", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("密钥", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("余额", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("额度", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("输出格式异常", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("未写入", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	private static void EnqueuePromptCapture(Action action)
	{
		if (action == null)
		{
			return;
		}
		lock (PromptCaptureLock)
		{
			PendingPromptCaptures.Enqueue(action);
		}
	}

	private static void ProcessPendingPromptCapture()
	{
		Action action = null;
		lock (PromptCaptureLock)
		{
			if (PendingPromptCaptures.Count > 0)
			{
				action = PendingPromptCaptures.Dequeue();
			}
		}
		if (action == null)
		{
			return;
		}
		action();
	}

	private static void StartMonologuePromptAndDraft(object npc, int about, string subtype)
	{
		StartMonologuePromptAndDraft(npc, about, subtype, 0);
	}

	private static void StartMonologuePromptAndDraft(object npc, int about, string subtype, int traceId)
	{
		int sessionGeneration = runtimeSessionGeneration;
		string npcName = GetNpcName(npc);
		int debugId = AddDebug("日常自语 " + npcName, "", "", "", "等待捕获");
		EnqueuePromptCapture(delegate
		{
			StartMonologuePromptAndDraftNow(npc, about, subtype, traceId, sessionGeneration, npcName, debugId);
		});
	}

	private static void StartMonologuePromptAndDraftNow(object npc, int about, string subtype, int traceId, int sessionGeneration, string npcName, int debugId)
	{
		if (!IsCurrentRuntimeSession(sessionGeneration))
		{
			FinishAiJobWithCooldown(sessionGeneration);
			return;
		}
		UpdateDebugPromptAndStatus(debugId, null, "读取数据中");
		MonologuePromptData data;
		float captureStart = PerfTraceNow();
		try
		{
			Log("DATA_CAPTURE_START mode=monologue; thread=main; npc=" + SafeLine(npcName));
			data = CaptureMonologuePromptData(npc);
			Log("DATA_CAPTURE_END mode=monologue; thread=main; npc=" + SafeLine(npcName) + "; ms=" + ElapsedMsSince(captureStart));
			RecordPerfTrace(traceId, "capture-main", "CaptureMonologuePromptData", captureStart, 8f, "npc=" + SafeLine(npcName));
		}
		catch (Exception ex)
		{
			LogError("MAIN_CAPTURE_FAILED mode=monologue; npc=" + SafeLine(npcName) + "; error=" + RealExceptionMessage(ex));
			UpdateDebug(debugId, "", FormatRecordLine("系统", "读取角色资料失败，已跳过本次自语。"), "捕获失败");
			FinishAiJobWithCooldown(sessionGeneration);
			return;
		}
		ThreadPool.QueueUserWorkItem(delegate
		{
			try
			{
				if (!IsCurrentRuntimeSession(sessionGeneration))
				{
					FinishAiJobWithCooldown(sessionGeneration);
					return;
				}
				float backgroundStart = PerfTraceNow();
				Log("BACKGROUND_PROMPT_START mode=monologue; npc=" + SafeLine(npcName));
				if (DebugModeSetting)
				{
					UpdateDebugPromptAndStatus(debugId, null, "编写提示词中");
				}
				float buildStart = PerfTraceNow();
				Log("PROMPT_TEXT_BUILD_START mode=monologue; npc=" + SafeLine(npcName));
				string prompt = BuildMonologuePromptFromData(data, subtype);
				prompt = ApplyUserPromptPrefix(prompt);
				Log("PROMPT_TEXT_BUILD_END mode=monologue; npc=" + SafeLine(npcName) + "; ms=" + ElapsedMsSince(buildStart));
				RecordPerfTrace(traceId, "prompt-bg", "BuildMonologuePrompt", buildStart, 8f, "npc=" + SafeLine(npcName));
				LogFullPromptIfEnabled("monologue", npcName, "", prompt);
				if (DebugModeSetting)
				{
					UpdateDebugPromptAndStatus(debugId, prompt, "提示词编写完成，等待发送");
				}
				RecordPerfTrace(traceId, "background", "PrepareMonologuePrompt", backgroundStart, 8f, "npc=" + SafeLine(npcName));
				StartMonologueAiRequest(npc, about, debugId, sessionGeneration, npcName, prompt, data.NeedsMemory, traceId);
			}
			catch (Exception ex)
			{
				LogError("BACKGROUND_CAPTURE_FAILED mode=monologue; npc=" + SafeLine(npcName) + "; error=" + RealExceptionMessage(ex));
				UpdateDebug(debugId, "", FormatRecordLine("系统", "后台读取角色资料失败，已跳过本次自语。"), "后台捕获失败");
				FinishAiJobWithCooldown(sessionGeneration);
			}
		});
	}

	private static void QueueMonologueLine(object npc, int about, string text, int debugId, int sessionGeneration, int traceId)
	{
		if (!IsCurrentRuntimeSession(sessionGeneration) || npc == null || string.IsNullOrEmpty(text))
		{
			return;
		}
		lastPlaybackCheckTime = 0f;
		lock (PendingLock)
		{
			PendingDialogueLines.Enqueue(new PendingLine
			{
				Npc = npc,
				About = about,
				Text = text,
				DuePlayTime = dialoguePlayClock,
				DebugId = debugId,
				SpeakerName = GetNpcName(npc),
				LineIndex = 1,
				DisplaySeconds = bubbleDisplaySeconds,
				ShowInDebug = false,
				SessionGeneration = sessionGeneration,
				TraceId = traceId
			});
		}
	}

	private static string ElapsedMs(float startRealtime)
	{
		return ((Time.realtimeSinceStartup - startRealtime) * 1000f).ToString("0.0", CultureInfo.InvariantCulture);
	}

	private static string ElapsedMsSince(float startPerfTime)
	{
		return ((PerfTraceNow() - startPerfTime) * 1000f).ToString("0.0", CultureInfo.InvariantCulture);
	}

	private static T CaptureStep<T>(string mode, string npcName, string partnerName, string step, Func<T> action)
	{
		float start = Time.realtimeSinceStartup;
		T result = action();
		float ms = (Time.realtimeSinceStartup - start) * 1000f;
		if (ms >= 20f)
		{
			string text = "PERF_CAPTURE_STEP mode=" + mode + "; npc=" + SafeLine(npcName);
			if (!string.IsNullOrEmpty(partnerName))
			{
				text += "; partner=" + SafeLine(partnerName);
			}
			Log(text + "; step=" + step + "; ms=" + ms.ToString("0.0", CultureInfo.InvariantCulture));
		}
		return result;
	}

	private static int NextPerfTraceId()
	{
		return Interlocked.Increment(ref nextPerfTraceId);
	}

	private static float PerfTraceNow()
	{
		return (float)(DateTime.UtcNow - PerfTraceEpochUtc).TotalSeconds;
	}

	public static float PerfTraceNowForUi()
	{
		return PerfTraceNow();
	}

	public static float RecordPerfTraceForUi(string scope, string step, float startRealtime, float thresholdMs, string detail = "")
	{
		return RecordPerfTrace(0, scope, step, startRealtime, thresholdMs, detail);
	}

	private static float RecordPerfTrace(int traceId, string scope, string step, float startRealtime, float thresholdMs, string detail = "")
	{
		float ms = (PerfTraceNow() - startRealtime) * 1000f;
		if (!PerfTracingEnabled)
		{
			return ms;
		}
		bool slow = ms >= thresholdMs;
		if (!slow && traceId == 0)
		{
			return ms;
		}
		string text = "PERF_TRACE trace=" + traceId.ToString(CultureInfo.InvariantCulture)
			+ "; scope=" + SafeLine(scope)
			+ "; step=" + SafeLine(step)
			+ "; ms=" + ms.ToString("0.0", CultureInfo.InvariantCulture);
		if (!string.IsNullOrEmpty(detail))
		{
			text += "; " + detail;
		}
		RememberPerfTrace(text);
		if (slow)
		{
			Log(text);
		}
		return ms;
	}

	private static void RememberPerfTrace(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		lock (PerfTraceLock)
		{
			RecentPerfTraceLines.Enqueue(text);
			while (RecentPerfTraceLines.Count > MaxRecentPerfTraceLines)
			{
				RecentPerfTraceLines.Dequeue();
			}
		}
	}

	private static void DumpRecentPerfTrace(string reason, int traceId)
	{
		if (!PerfTracingEnabled)
		{
			return;
		}
		float now = PerfTraceNow();
		if (now < nextPerfRecentDumpRealtime)
		{
			return;
		}
		nextPerfRecentDumpRealtime = now + 1f;
		string[] lines;
		lock (PerfTraceLock)
		{
			lines = RecentPerfTraceLines.ToArray();
		}
		if (lines == null || lines.Length == 0)
		{
			return;
		}
		StringBuilder builder = new StringBuilder();
		int start = Math.Max(0, lines.Length - 16);
		for (int i = start; i < lines.Length; i++)
		{
			if (builder.Length > 0)
			{
				builder.Append(" || ");
			}
			builder.Append(lines[i]);
			if (builder.Length > 3600)
			{
				break;
			}
		}
		Log("PERF_TRACE_RECENT reason=" + SafeLine(reason) + "; trace=" + traceId.ToString(CultureInfo.InvariantCulture) + "; recent=" + SafeLine(builder.ToString()));
	}

	private static void StartMonologueAiRequest(object npc, int about, int debugId, int sessionGeneration, string npcName, string prompt, bool needMemory, int traceId)
	{
		ThreadPool.QueueUserWorkItem(delegate
		{
			try
			{
				if (!IsCurrentRuntimeSession(sessionGeneration))
				{
					FinishAiJobWithCooldown(sessionGeneration);
					return;
				}
				float aiStart = PerfTraceNow();
				string text = CallAi("你是修仙模拟游戏角色自言自语写作助手，只输出一个合法 JSON 对象。", prompt, 180);
				RecordPerfTrace(traceId, "ai", "CallAiMonologue", aiStart, 1000f, "npc=" + SafeLine(npcName));
				if (!IsCurrentRuntimeSession(sessionGeneration))
				{
					Log("AI_RESULT_DISCARDED reason=session-changed; type=monologue; npc=" + SafeLine(npcName));
					return;
				}
				if (string.IsNullOrEmpty(text))
				{
					UpdateDebug(debugId, "", ApiFailureText(), "AI 失败，未写入");
					FinishAiJobWithCooldown(sessionGeneration);
				}
				else
				{
					float parseStart = PerfTraceNow();
					string line = ParseMonologueLine(text);
					RecordPerfTrace(traceId, "ai", "ParseMonologueLine", parseStart, 8f, "npc=" + SafeLine(npcName));
					if (string.IsNullOrEmpty(line))
					{
						UpdateDebug(debugId, DebugModeSetting ? text : "", FormatRecordLine("系统", "AI输出格式异常，未写入游戏。"), "AI 失败，未写入");
						FinishAiJobWithCooldown(sessionGeneration);
						return;
					}
					if (DebugModeSetting)
					{
						UpdateDebug(debugId, text, "", "AI 已返回，等待写回");
					}
					QueueMonologueLine(npc, about, line, debugId, sessionGeneration, traceId);
					if (needMemory)
					{
						EnqueueWrite(npc, about, line, debugId, "自言自语已写回", sessionGeneration, traceId);
					}
				}
			}
			catch (Exception ex)
			{
				LogError("StartMonologueAiRequest failed: " + RealExceptionMessage(ex));
				FinishAiJobWithCooldown(sessionGeneration);
			}
		});
	}

	private static void StartDialoguePromptAndDraft(object npcA, object npcB, int about, string subtype, int rounds)
	{
		StartDialoguePromptAndDraft(npcA, npcB, about, subtype, rounds, 0);
	}

	private static void StartDialoguePromptAndDraft(object npcA, object npcB, int about, string subtype, int rounds, int traceId)
	{
		int sessionGeneration = runtimeSessionGeneration;
		string npcNameA = GetNpcName(npcA);
		string npcNameB = GetNpcName(npcB);
		int debugId = AddDebug("日常对话 " + npcNameA + " / " + npcNameB, "", "", "", "等待捕获");
		EnqueuePromptCapture(delegate
		{
			StartDialoguePromptAndDraftNow(npcA, npcB, about, subtype, rounds, traceId, sessionGeneration, npcNameA, npcNameB, debugId);
		});
	}

	private static void StartDialoguePromptAndDraftNow(object npcA, object npcB, int about, string subtype, int rounds, int traceId, int sessionGeneration, string npcNameA, string npcNameB, int debugId)
	{
		if (!IsCurrentRuntimeSession(sessionGeneration))
		{
			FinishAiJobWithCooldown(sessionGeneration);
			return;
		}
		UpdateDebugPromptAndStatus(debugId, null, "读取数据中");
		DialoguePromptData data;
		float captureStart = PerfTraceNow();
		try
		{
			Log("DATA_CAPTURE_START mode=dialogue; thread=main; npc=" + SafeLine(npcNameA) + "; partner=" + SafeLine(npcNameB));
			data = CaptureDialoguePromptData(npcA, npcB);
			Log("DATA_CAPTURE_END mode=dialogue; thread=main; npc=" + SafeLine(npcNameA) + "; partner=" + SafeLine(npcNameB) + "; ms=" + ElapsedMsSince(captureStart));
			RecordPerfTrace(traceId, "capture-main", "CaptureDialoguePromptData", captureStart, 8f, "npc=" + SafeLine(npcNameA) + "; partner=" + SafeLine(npcNameB));
		}
		catch (Exception ex)
		{
			LogError("MAIN_CAPTURE_FAILED mode=dialogue; npc=" + SafeLine(npcNameA) + "; partner=" + SafeLine(npcNameB) + "; error=" + RealExceptionMessage(ex));
			UpdateDebug(debugId, "", FormatRecordLine("系统", "读取角色资料失败，已跳过本次对话。"), "捕获失败");
			FinishAiJobWithCooldown(sessionGeneration);
			return;
		}
		ThreadPool.QueueUserWorkItem(delegate
		{
			try
			{
				if (!IsCurrentRuntimeSession(sessionGeneration))
				{
					FinishAiJobWithCooldown(sessionGeneration);
					return;
				}
				float backgroundStart = PerfTraceNow();
				Log("BACKGROUND_PROMPT_START mode=dialogue; npc=" + SafeLine(npcNameA) + "; partner=" + SafeLine(npcNameB));
				if (DebugModeSetting)
				{
					UpdateDebugPromptAndStatus(debugId, null, "编写提示词中");
				}
				float buildStart = PerfTraceNow();
				Log("PROMPT_TEXT_BUILD_START mode=dialogue; npc=" + SafeLine(npcNameA) + "; partner=" + SafeLine(npcNameB));
				string prompt = BuildDialoguePromptFromData(data, subtype, rounds);
				prompt = ApplyUserPromptPrefix(prompt);
				Log("PROMPT_TEXT_BUILD_END mode=dialogue; npc=" + SafeLine(npcNameA) + "; partner=" + SafeLine(npcNameB) + "; ms=" + ElapsedMsSince(buildStart));
				RecordPerfTrace(traceId, "prompt-bg", "BuildDialoguePrompt", buildStart, 8f, "npc=" + SafeLine(npcNameA) + "; partner=" + SafeLine(npcNameB));
				LogFullPromptIfEnabled("dialogue", npcNameA, npcNameB, prompt);
				if (DebugModeSetting)
				{
					UpdateDebugPromptAndStatus(debugId, prompt, "提示词编写完成，等待发送");
				}
				RecordPerfTrace(traceId, "background", "PrepareDialoguePrompt", backgroundStart, 8f, "npc=" + SafeLine(npcNameA) + "; partner=" + SafeLine(npcNameB));
				StartDialogueAiRequest(npcA, npcB, about, debugId, sessionGeneration, npcNameA, npcNameB, prompt, rounds, data.NeedsMemoryA, data.NeedsMemoryB, traceId);
			}
			catch (Exception ex)
			{
				LogError("BACKGROUND_CAPTURE_FAILED mode=dialogue; npc=" + SafeLine(npcNameA) + "; partner=" + SafeLine(npcNameB) + "; error=" + RealExceptionMessage(ex));
				UpdateDebug(debugId, "", FormatRecordLine("系统", "后台读取角色资料失败，已跳过本次对话。"), "后台捕获失败");
				FinishAiJobWithCooldown(sessionGeneration);
			}
		});
	}

	private static void LogFullPromptIfEnabled(string mode, string npcName, string partnerName, string prompt)
	{
		if (!showFullPrompt || string.IsNullOrEmpty(prompt))
		{
			return;
		}
		string header = "PROMPT_FULL mode=" + SafeLine(mode) + "; npc=" + SafeLine(npcName);
		if (!string.IsNullOrEmpty(partnerName))
		{
			header += "; partner=" + SafeLine(partnerName);
		}
		Log(header + "; text=" + SafeLine(prompt));
	}

	private static void StartDialogueAiRequest(object npcA, object npcB, int about, int debugId, int sessionGeneration, string npcNameA, string npcNameB, string prompt, int rounds, bool needMemoryA, bool needMemoryB, int traceId)
	{
		int expectedLines = Math.Max(2, rounds * 2);
		ThreadPool.QueueUserWorkItem(delegate
		{
			try
			{
				if (!IsCurrentRuntimeSession(sessionGeneration))
				{
					FinishAiJobWithCooldown(sessionGeneration);
					return;
				}
				float aiStart = PerfTraceNow();
				string text = CallAi("你是修仙模拟游戏角色对话写作助手，只输出一个合法 JSON 对象。", prompt, 520 + expectedLines * 60);
				RecordPerfTrace(traceId, "ai", "CallAiDialogue", aiStart, 1000f, "npc=" + SafeLine(npcNameA) + "; partner=" + SafeLine(npcNameB));
				if (!IsCurrentRuntimeSession(sessionGeneration))
				{
					Log("AI_RESULT_DISCARDED reason=session-changed; type=dialogue; npc=" + SafeLine(npcNameA) + "; partner=" + SafeLine(npcNameB));
					return;
				}
				float parseStart = PerfTraceNow();
				DialogueDraft dialogueDraft = ParseDialogueDraft(text, npcNameA, npcNameB, expectedLines);
				RecordPerfTrace(traceId, "ai", "ParseDialogueDraft", parseStart, 8f, "npc=" + SafeLine(npcNameA) + "; partner=" + SafeLine(npcNameB));
				int playableLines = NormalizePlayableDialogueLineCount(dialogueDraft.Lines.Count, expectedLines);
				if (playableLines < 2)
				{
					UpdateDebug(debugId, DebugModeSetting ? text : "", FormatRecordLine("系统", "AI输出格式异常，未写入游戏。"), "AI 失败，未写入");
					FinishAiJobWithCooldown(sessionGeneration);
				}
				else
				{
					if (DebugModeSetting)
					{
						UpdateDebug(debugId, text, "", "AI 已返回，等待逐句播放");
					}
					QueueDialogueLines(npcA, npcB, about, dialogueDraft, debugId, playableLines, sessionGeneration, needMemoryA, needMemoryB, traceId);
				}
			}
			catch (Exception ex)
			{
				LogError("StartDialogueAiRequest failed: " + RealExceptionMessage(ex));
				FinishAiJobWithCooldown(sessionGeneration);
			}
		});
	}

	private static int NormalizePlayableDialogueLineCount(int actualLines, int expectedLines)
	{
		int count = Math.Min(actualLines, expectedLines);
		if (count % 2 != 0) count--;
		return Math.Max(0, count);
	}

	private static void QueueDialogueLines(object npcA, object npcB, int about, DialogueDraft draft, int debugId, int expectedLines, int sessionGeneration, bool needMemoryA, bool needMemoryB, int traceId)
	{
		if (!IsCurrentRuntimeSession(sessionGeneration))
		{
			return;
		}
		float queueStart = PerfTraceNow();
		string npcName = GetNpcName(npcA);
		string npcName2 = GetNpcName(npcB);
		float bubbleStartTime = dialoguePlayClock;
		int lineCount = Math.Min(expectedLines, draft.Lines.Count);
		float roundGap = Math.Max(0f, dialogueLineInterval);
		float replyGap = Math.Max(0f, replyBubbleGapSeconds);
		List<PendingLine> lines = new List<PendingLine>();
		for (int i = 0; i < lineCount; i++)
		{
			bool flag = i % 2 == 0;
			int roundIndex = i / 2;
			float lineDelay = (float)roundIndex * (replyGap + roundGap) + (flag ? 0f : replyGap);
			float displaySeconds = flag ? bubbleDisplaySeconds : Math.Max(1f, bubbleDisplaySeconds - 1f);
			lines.Add(new PendingLine
			{
				Npc = (flag ? npcA : npcB),
				About = about,
				Text = draft.Lines[i],
				DuePlayTime = bubbleStartTime + lineDelay,
				DebugId = debugId,
				SpeakerName = (flag ? npcName : npcName2),
				LineIndex = i + 1,
				DisplaySeconds = displaySeconds,
				ShowInDebug = true,
				SessionGeneration = sessionGeneration,
				TraceId = traceId
			});
		}
		float lastLineDueTime = bubbleStartTime;
		if (lineCount > 0)
		{
			int lastIndex = lineCount - 1;
			bool lastIsA = lastIndex % 2 == 0;
			int lastRoundIndex = lastIndex / 2;
			lastLineDueTime = bubbleStartTime + (float)lastRoundIndex * (replyGap + roundGap) + (lastIsA ? 0f : replyGap);
		}
		float impressionStart = lastLineDueTime + (lineCount > 0 ? Math.Max(1f, bubbleDisplaySeconds) : 0f);
		List<PendingLine> impressionLines = new List<PendingLine>();
		List<PendingWrite> impressionWrites = new List<PendingWrite>();
		if (needMemoryA)
		{
			string memoryText = BuildPartnerSummaryMemory(npcName2, draft.SummaryA);
			if (!string.IsNullOrEmpty(memoryText))
			{
				AddPreparedImpression(npcA, about, npcName, memoryText, impressionStart, debugId, lineCount + 1, "角色A印象记忆已写回", sessionGeneration, traceId, impressionLines, impressionWrites);
			}
		}
		if (needMemoryB)
		{
			string memoryText = BuildPartnerSummaryMemory(npcName, draft.SummaryB);
			if (!string.IsNullOrEmpty(memoryText))
			{
				AddPreparedImpression(npcB, about, npcName2, memoryText, impressionStart + replyGap, debugId, lineCount + 2, "角色B印象记忆已写回", sessionGeneration, traceId, impressionLines, impressionWrites);
			}
		}
		lastPlaybackCheckTime = 0f;
		lock (PendingLock)
		{
			for (int i = 0; i < lines.Count; i++)
			{
				PendingDialogueLines.Enqueue(lines[i]);
			}
			for (int i = 0; i < impressionLines.Count; i++)
			{
				PendingDialogueLines.Enqueue(impressionLines[i]);
			}
			for (int i = 0; i < impressionWrites.Count; i++)
			{
				PendingWrites.Enqueue(impressionWrites[i]);
			}
			dialogueInProgress = true;
			dialogueLockedUntil = 0f;
		}
		RecordPerfTrace(traceId, "playback", "QueueDialogueLines", queueStart, 8f, "lines=" + lineCount.ToString(CultureInfo.InvariantCulture));
	}

	private static void AddPreparedImpression(object npc, int about, string speakerName, string memoryText, float dueTime, int debugId, int lineIndex, string status, int sessionGeneration, int traceId, List<PendingLine> lines, List<PendingWrite> writes)
	{
		if (npc == null || string.IsNullOrEmpty(memoryText) || !IsCurrentRuntimeSession(sessionGeneration))
		{
			return;
		}
		if (!showSummaryBubble)
		{
			writes.Add(BuildPendingWrite(npc, about, memoryText, debugId, status, sessionGeneration, dueTime, false, traceId));
			return;
		}
		lines.Add(BuildImpressionPendingLine(npc, about, speakerName, memoryText, dueTime, debugId, lineIndex, status, sessionGeneration, traceId));
	}

	private static PendingLine BuildImpressionPendingLine(object npc, int about, string speakerName, string memoryText, float dueTime, int debugId, int lineIndex, string status, int sessionGeneration, int traceId)
	{
		return new PendingLine
		{
			Npc = npc,
			About = about,
			Text = "【印象】" + StripPartnerMemoryPrefix(memoryText),
			DuePlayTime = dueTime,
			DebugId = debugId,
			SpeakerName = speakerName,
			LineIndex = lineIndex,
			DisplaySeconds = bubbleDisplaySeconds,
			MemoryText = memoryText,
			MemoryStatus = status,
			SessionGeneration = sessionGeneration,
			TraceId = traceId
		};
	}

	private static PendingWrite BuildPendingWrite(object npc, int about, string text, int debugId, string status, int sessionGeneration, float duePlayTime, bool showInDebug, int traceId)
	{
		return new PendingWrite
		{
			Npc = npc,
			About = about,
			Text = text,
			DuePlayTime = duePlayTime,
			DebugId = debugId,
			SpeakerName = GetNpcName(npc),
			Status = status,
			ShowInDebug = showInDebug,
			SessionGeneration = sessionGeneration,
			TraceId = traceId
		};
	}

	private static bool IsPlayerSectMemberForMemory(object npc)
	{
		return IsStrictPlayerSectMember(npc) && !IsJoinerOrAttackerForMemory(npc);
	}

	private static bool IsJoinerOrAttackerForMemory(object npc)
	{
		NpcReferenceStatus status = CollectNpcReferenceStatus(npc, null);
		return status != null && (status.IsJoiner || status.IsAttacker);
	}

	private static void QueueImpressionLine(object npc, int about, string speakerName, string memoryText, float dueTime, int debugId, int lineIndex, string status, int sessionGeneration, int traceId)
	{
		if (npc == null || string.IsNullOrEmpty(memoryText) || !IsCurrentRuntimeSession(sessionGeneration))
		{
			return;
		}
		if (!showSummaryBubble)
		{
			EnqueueWriteAt(npc, about, memoryText, debugId, status, sessionGeneration, dueTime, false, traceId);
			return;
		}
		PendingDialogueLines.Enqueue(new PendingLine
		{
			Npc = npc,
			About = about,
			Text = "【印象】" + StripPartnerMemoryPrefix(memoryText),
			DuePlayTime = dueTime,
			DebugId = debugId,
			SpeakerName = speakerName,
			LineIndex = lineIndex,
			DisplaySeconds = bubbleDisplaySeconds,
			MemoryText = memoryText,
			MemoryStatus = status,
			SessionGeneration = sessionGeneration,
			TraceId = traceId
		});
	}

	private static string StripPartnerMemoryPrefix(string text)
	{
		string value = NormalizeAiOutput(text);
		if (string.IsNullOrEmpty(value))
		{
			return "";
		}
		Match match = Regex.Match(value, "^对[^：:]{1,24}[：:]\\s*(.+)$", RegexOptions.Singleline);
		if (match.Success)
		{
			return match.Groups[1].Value.Trim();
		}
		return value;
	}

	private static void ProcessPendingWrites()
	{
		float processStart = PerfTraceNow();
		PendingWrite pendingWrite = null;
		lock (PendingLock)
		{
			if (PendingWrites.Count > 0 && PendingWrites.Peek().DuePlayTime <= dialoguePlayClock)
			{
				pendingWrite = PendingWrites.Dequeue();
			}
		}
		if (pendingWrite == null || pendingWrite.Npc == null || string.IsNullOrEmpty(pendingWrite.Text))
		{
			return;
		}
		if (!IsCurrentRuntimeSession(pendingWrite.SessionGeneration))
		{
			Log("PENDING_WRITE_DISCARDED reason=session-changed; npc=" + SafeLine(pendingWrite.SpeakerName));
			return;
		}
		try
		{
			suppressMemoryPrefix = true;
			suppressDialogBubblePrefix = true;
			float writeStart = PerfTraceNow();
			Invoke(pendingWrite.Npc, "AddMemery", pendingWrite.Text, pendingWrite.About);
			RecordPerfTrace(pendingWrite.TraceId, "playback", "AddMemery", writeStart, 8f, "npc=" + SafeLine(pendingWrite.SpeakerName));
			if (pendingWrite.ShowInDebug)
			{
				UpdateDebug(pendingWrite.DebugId, "", FormatRecordLine(pendingWrite.SpeakerName, pendingWrite.Text), pendingWrite.Status);
			}
			Log("WRITE_MEMORY status=" + SafeLine(pendingWrite.Status) + "; playClock=" + dialoguePlayClock.ToString("0.###", CultureInfo.InvariantCulture) + "; realtime=" + Time.realtimeSinceStartup.ToString("0.###", CultureInfo.InvariantCulture) + "; npc=" + SafeLine(pendingWrite.SpeakerName) + "; text=" + SafeLine(pendingWrite.Text));
		}
		finally
		{
			suppressDialogBubblePrefix = false;
			suppressMemoryPrefix = false;
			MaybeFinishDialogue();
			RecordPerfTrace(pendingWrite.TraceId, "playback", "ProcessPendingWritesTotal", processStart, 8f, "npc=" + SafeLine(pendingWrite.SpeakerName));
		}
	}

	private static void ProcessPendingDialogueLines()
	{
		float processStart = PerfTraceNow();
		PendingLine pendingLine = null;
		lock (PendingLock)
		{
			if (PendingDialogueLines.Count > 0 && PendingDialogueLines.Peek().DuePlayTime <= dialoguePlayClock)
			{
				pendingLine = PendingDialogueLines.Dequeue();
			}
		}
		if (pendingLine == null || pendingLine.Npc == null || string.IsNullOrEmpty(pendingLine.Text))
		{
			return;
		}
		if (!IsCurrentRuntimeSession(pendingLine.SessionGeneration))
		{
			Log("PENDING_LINE_DISCARDED reason=session-changed; npc=" + SafeLine(GetNpcName(pendingLine.Npc)));
			return;
		}
		try
		{
			float bubbleStart = PerfTraceNow();
			string text = ShowBubbleOnly(pendingLine.Npc, pendingLine.Text, pendingLine.About, pendingLine.DisplaySeconds);
			RecordPerfTrace(pendingLine.TraceId, "playback", "ShowBubbleOnly", bubbleStart, 8f, "npc=" + SafeLine(pendingLine.SpeakerName) + "; line=" + pendingLine.LineIndex.ToString(CultureInfo.InvariantCulture));
			if (pendingLine.ShowInDebug)
			{
				UpdateDebug(pendingLine.DebugId, "", FormatRecordLine(pendingLine.SpeakerName, pendingLine.Text), "对话气泡播放中");
			}
			Log("DIALOGUE_BUBBLE line=" + pendingLine.LineIndex.ToString(CultureInfo.InvariantCulture) + "; mode=" + SafeLine(text) + "; playClock=" + dialoguePlayClock.ToString("0.###", CultureInfo.InvariantCulture) + "; realtime=" + Time.realtimeSinceStartup.ToString("0.###", CultureInfo.InvariantCulture) + "; npc=" + SafeLine(pendingLine.SpeakerName) + "; text=" + SafeLine(pendingLine.Text));
			if (!string.IsNullOrEmpty(pendingLine.MemoryText))
			{
				float memoryStart = PerfTraceNow();
				WriteMemorySilently(pendingLine.Npc, pendingLine.About, pendingLine.MemoryText, pendingLine.DebugId, pendingLine.MemoryStatus, pendingLine.SpeakerName);
				RecordPerfTrace(pendingLine.TraceId, "playback", "WriteMemorySilently", memoryStart, 8f, "npc=" + SafeLine(pendingLine.SpeakerName));
			}
		}
		finally
		{
			MaybeFinishDialogue();
			RecordPerfTrace(pendingLine.TraceId, "playback", "ProcessPendingDialogueLinesTotal", processStart, 8f, "npc=" + SafeLine(pendingLine.SpeakerName));
		}
	}

	private static void EnqueueWrite(object npc, int about, string text, int debugId, string status, int sessionGeneration, int traceId = 0)
	{
		EnqueueWriteAt(npc, about, text, debugId, status, sessionGeneration, dialoguePlayClock, true, traceId);
	}

	private static void EnqueueWriteAt(object npc, int about, string text, int debugId, string status, int sessionGeneration, float duePlayTime, bool showInDebug, int traceId = 0)
	{
		if (!IsCurrentRuntimeSession(sessionGeneration))
		{
			return;
		}
		lock (PendingLock)
		{
			PendingWrites.Enqueue(BuildPendingWrite(npc, about, text, debugId, status, sessionGeneration, duePlayTime, showInDebug, traceId));
		}
	}

	private static bool IsDialogueBusy()
	{
		if (dialogueInProgress)
		{
			return true;
		}
		if (dialogueLockedUntil > 0f && GetGameClockSeconds() < (double)dialogueLockedUntil)
		{
			return true;
		}
		lock (PendingLock)
		{
			return PendingDialogueLines.Count > 0 || PendingWrites.Count > 0;
		}
	}

	private static void MaybeFinishDialogue()
	{
		lock (PendingLock)
		{
			if (PendingDialogueLines.Count == 0 && PendingWrites.Count == 0 && dialogueInProgress)
			{
				dialogueInProgress = false;
				dialogueLockedUntil = 0f;
				aiCooldownUntilPlayClock = dialoguePlayClock + aiTriggerCooldownSeconds;
				lastPlaybackCheckTime = 0f;
			}
		}
	}

	private static void WriteMemorySilently(object npc, int about, string text, int debugId, string status)
	{
		WriteMemorySilently(npc, about, text, debugId, status, GetNpcName(npc));
	}

	private static void WriteMemorySilently(object npc, int about, string text, int debugId, string status, string speakerName)
	{
		if (npc == null || string.IsNullOrEmpty(text))
		{
			return;
		}
		try
		{
			suppressMemoryPrefix = true;
			suppressDialogBubblePrefix = true;
			Invoke(npc, "AddMemery", text, about);
			Log("WRITE_MEMORY status=" + SafeLine(status) + "; playClock=" + dialoguePlayClock.ToString("0.###", CultureInfo.InvariantCulture) + "; npc=" + SafeLine(speakerName) + "; text=" + SafeLine(text));
		}
		finally
		{
			suppressDialogBubblePrefix = false;
			suppressMemoryPrefix = false;
		}
	}

	private static void FinishAiJobWithCooldown()
	{
		FinishAiJobWithCooldown(runtimeSessionGeneration);
	}

	private static void FinishAiJobWithCooldown(int sessionGeneration)
	{
		if (!IsCurrentRuntimeSession(sessionGeneration))
		{
			return;
		}
		lock (PendingLock)
		{
			dialogueInProgress = false;
			dialogueLockedUntil = 0f;
			aiCooldownUntilPlayClock = dialoguePlayClock + aiTriggerCooldownSeconds;
			lastPlaybackCheckTime = 0f;
		}
	}

	private static bool IsCurrentRuntimeSession(int sessionGeneration)
	{
		return gameSessionActive && sessionGeneration == runtimeSessionGeneration;
	}

	private static void TryStartDailyDialogueByTimer()
	{
		if (worldReadyRealtime <= 0f || Time.realtimeSinceStartup < worldReadyRealtime)
		{
			return;
		}
		if (dialoguePlayClock <= 0f)
		{
			return;
		}
		if (nextDailyTriggerPlayClock <= 0f)
		{
			nextDailyTriggerPlayClock = dialoguePlayClock + Math.Max(0f, aiTriggerCooldownSeconds);
			return;
		}
		if (dialoguePlayClock < nextDailyTriggerPlayClock || dialoguePlayClock < aiCooldownUntilPlayClock || IsDialogueBusy())
		{
			return;
		}
		float worldCheckStart = PerfTraceNow();
		int mapSignature;
		if (!IsGameWorldReady(out mapSignature))
		{
			RecordPerfTrace(0, "main", "TriggerWorldReadyCheck", worldCheckStart, 8f, "result=false");
			return;
		}
		RecordPerfTrace(0, "main", "TriggerWorldReadyCheck", worldCheckStart, 8f, "result=true");
		if (mapSignature != 0 && activeMapSignature != 0 && mapSignature != activeMapSignature)
		{
			activeMapSignature = mapSignature;
			ResetRuntimeSessionState("map changed at trigger");
			worldReadyRealtime = Time.realtimeSinceStartup + WorldStabilizeDelaySeconds;
			nextWindowRecoverCheckRealtime = 0f;
			Log("GAME_SESSION map changed at trigger; signature=" + mapSignature.ToString(CultureInfo.InvariantCulture) + "; stableAfter=" + WorldStabilizeDelaySeconds.ToString("0.###", CultureInfo.InvariantCulture));
			return;
		}
		if (activeMapSignature == 0)
		{
			activeMapSignature = mapSignature;
		}
		lock (PendingLock)
		{
			dialogueInProgress = true;
			nextDailyTriggerPlayClock = dialoguePlayClock + Math.Max(1f, aiTriggerCooldownSeconds);
		}
		StartDailyDialogueSelectionAndDraft();
	}

	private static void StartDailyDialogueSelectionAndDraft()
	{
		object speaker = null;
		int traceId = NextPerfTraceId();
		float traceStart = PerfTraceNow();
		Log("PERF_TRACE_START trace=" + traceId.ToString(CultureInfo.InvariantCulture) + "; scope=daily; step=StartDailyDialogueSelectionAndDraft");
		try
		{
			float chooseSpeakerStart = PerfTraceNow();
			speaker = ChooseDailySpeaker(traceId);
			RecordPerfTrace(traceId, "select", "ChooseDailySpeaker", chooseSpeakerStart, 8f);
			if (speaker == null)
			{
				FinishAiJobWithCooldown();
				RecordPerfTrace(traceId, "daily", "StartDailyDialogueSelectionAndDraftTotal", traceStart, 8f, "result=no-speaker");
				return;
			}
			float nearbyStart = PerfTraceNow();
			List<NearbyNpc> nearby = CollectNearbyNpcs(speaker, traceId);
			RecordPerfTrace(traceId, "select", "CollectNearbyNpcs", nearbyStart, 8f, "npc=" + SafeLine(GetNpcName(speaker)) + "; nearby=" + nearby.Count.ToString(CultureInfo.InvariantCulture));
			float chooseEventStart = PerfTraceNow();
			TimedEventSelection selection = ChooseTimedDailyEvent(speaker, nearby, traceId);
			RecordPerfTrace(traceId, "select", "ChooseTimedDailyEvent", chooseEventStart, 8f, "npc=" + SafeLine(GetNpcName(speaker)));
			if (selection != null && selection.Mode == "companion" && selection.Partner != null)
			{
				Log("DAILY_TIMER_TRIGGER category=" + SafeLine(selection.Category) + "; mode=dialogue; npc=" + SafeLine(GetNpcName(speaker)) + "; partner=" + SafeLine(GetNpcName(selection.Partner)) + "; subtype=" + SafeLine(selection.Subtype) + "; rounds=" + selection.Rounds.ToString(CultureInfo.InvariantCulture));
				StartDialoguePromptAndDraft(speaker, selection.Partner, 9, selection.Subtype, selection.Rounds, traceId);
			}
			else
			{
				string subtype = selection == null ? RandomDailyMonologueEvent() : selection.Subtype;
				string category = selection == null ? "日常" : selection.Category;
				Log("DAILY_TIMER_TRIGGER category=" + SafeLine(category) + "; mode=monologue; npc=" + SafeLine(GetNpcName(speaker)) + "; subtype=" + SafeLine(subtype));
				StartMonologuePromptAndDraft(speaker, 9, subtype, traceId);
			}
			RecordPerfTrace(traceId, "daily", "StartDailyDialogueSelectionAndDraftTotal", traceStart, 8f, "npc=" + SafeLine(GetNpcName(speaker)));
		}
		catch (Exception ex)
		{
			FinishAiJobWithCooldown();
			LogError("StartDailyDialogueSelectionAndDraft failed: " + RealExceptionMessage(ex) + "; npc=" + SafeLine(GetNpcName(speaker)));
			RecordPerfTrace(traceId, "daily", "StartDailyDialogueSelectionAndDraftTotal", traceStart, 8f, "result=failed; npc=" + SafeLine(GetNpcName(speaker)));
		}
	}

	private static object ChooseDailySpeaker()
	{
		return ChooseDailySpeaker(0);
	}

	private static object ChooseDailySpeaker(int traceId)
	{
		float totalStart = PerfTraceNow();
		float candidatesStart = PerfTraceNow();
		List<DialogueCandidate> candidates = GetDialogueCandidates(traceId);
		RecordPerfTrace(traceId, "select", "ChooseDailySpeakerGetCandidates", candidatesStart, 6f, "candidates=" + candidates.Count.ToString(CultureInfo.InvariantCulture));
		if (candidates.Count == 0)
		{
			RecordPerfTrace(traceId, "select", "ChooseDailySpeakerTotal", totalStart, 6f, "result=none; candidates=0");
			return null;
		}
		int attempts = Math.Min(candidates.Count, 12);
		int randomChecks = 0;
		float randomStart = PerfTraceNow();
		for (int i = 0; i < attempts; i++)
		{
			DialogueCandidate candidate = candidates[Rng.Next(candidates.Count)];
			randomChecks++;
			if (IsValidDailySpeakerCandidate(candidate, traceId))
			{
				RecordPerfTrace(traceId, "select", "ChooseDailySpeakerRandom", randomStart, 6f, "checks=" + randomChecks.ToString(CultureInfo.InvariantCulture) + "; result=" + SafeLine(candidate.Name));
				RecordPerfTrace(traceId, "select", "ChooseDailySpeakerTotal", totalStart, 6f, "result=random; candidates=" + candidates.Count.ToString(CultureInfo.InvariantCulture));
				return candidate.Npc;
			}
		}
		RecordPerfTrace(traceId, "select", "ChooseDailySpeakerRandom", randomStart, 6f, "checks=" + randomChecks.ToString(CultureInfo.InvariantCulture) + "; result=none");
		int fallbackChecks = 0;
		float fallbackStart = PerfTraceNow();
		for (int i = 0; i < candidates.Count; i++)
		{
			fallbackChecks++;
			if (IsValidDailySpeakerCandidate(candidates[i], traceId))
			{
				RecordPerfTrace(traceId, "select", "ChooseDailySpeakerFallback", fallbackStart, 6f, "checks=" + fallbackChecks.ToString(CultureInfo.InvariantCulture) + "; result=" + SafeLine(candidates[i].Name));
				RecordPerfTrace(traceId, "select", "ChooseDailySpeakerTotal", totalStart, 6f, "result=fallback; candidates=" + candidates.Count.ToString(CultureInfo.InvariantCulture));
				return candidates[i].Npc;
			}
		}
		RecordPerfTrace(traceId, "select", "ChooseDailySpeakerFallback", fallbackStart, 6f, "checks=" + fallbackChecks.ToString(CultureInfo.InvariantCulture) + "; result=none");
		RecordPerfTrace(traceId, "select", "ChooseDailySpeakerTotal", totalStart, 6f, "result=none; candidates=" + candidates.Count.ToString(CultureInfo.InvariantCulture));
		return null;
	}

	private static bool IsValidDailySpeakerCandidate(DialogueCandidate candidate, int traceId)
	{
		if (candidate == null || candidate.Npc == null)
		{
			return false;
		}
		float statusStart = PerfTraceNow();
		bool skip = ShouldSkipDailySpeakerCandidateFast(candidate.Npc);
		RecordPerfTrace(traceId, "select", "ValidateSpeakerFastStatus", statusStart, 8f, "npc=" + SafeLine(candidate.Name) + "; result=" + (skip ? "skip" : "ok"));
		return !skip;
	}

	private static void AdvanceDialoguePlayClock()
	{
		dialoguePlaybackCanProcessFrame = false;
		float realtimeSinceStartup = Time.realtimeSinceStartup;
		if (!(lastPlaybackCheckTime > 0f) || !(realtimeSinceStartup - lastPlaybackCheckTime < 0.25f))
		{
			float num = ((lastPlaybackCheckTime <= 0f) ? 0f : (realtimeSinceStartup - lastPlaybackCheckTime));
			lastPlaybackCheckTime = realtimeSinceStartup;
			if (!(num <= 0f) && IsGameWorldAdvancingForPlayback())
			{
				dialoguePlayClock += num;
				dialoguePlaybackCanProcessFrame = true;
			}
		}
	}

	private static bool IsGameWorldAdvancingForPlayback()
	{
		if (IsGamePausedByKnownState())
		{
			return false;
		}
		double gameClock = GetGameClockSeconds();
		if (gameClock <= 0.0)
		{
			return true;
		}
		if (lastPlaybackGameClock < 0.0)
		{
			lastPlaybackGameClock = gameClock;
			return false;
		}
		if (Math.Abs(gameClock - lastPlaybackGameClock) < 0.001)
		{
			return false;
		}
		lastPlaybackGameClock = gameClock;
		return true;
	}

	private static bool HasPendingPlayback()
	{
		lock (PendingLock)
		{
			return dialogueInProgress || PendingDialogueLines.Count > 0 || PendingWrites.Count > 0 || dialoguePlayClock < aiCooldownUntilPlayClock;
		}
	}

	private static bool IsGamePausedByKnownState()
	{
		if (Time.timeScale <= 0.001f)
		{
			return true;
		}
		object gameMain = FirstNonNull(GetFieldOrProperty(TypeByName("GameMain"), "Instance"), GetFieldOrProperty(TypeByName("GameMain"), "inst"), GetFieldOrProperty(TypeByName("GameMain"), "self"));
		object world = GetWorldInstance();
		object pauseValue = FirstNonNull(
			GetFieldOrProperty(gameMain, "Pause"),
			GetFieldOrProperty(gameMain, "Paused"),
			GetFieldOrProperty(gameMain, "IsPaused"),
			GetFieldOrProperty(gameMain, "GamePaused"),
			GetFieldOrProperty(gameMain, "isPause"),
			GetFieldOrProperty(gameMain, "m_bPause"),
			GetFieldOrProperty(world, "Pause"),
			GetFieldOrProperty(world, "Paused"),
			GetFieldOrProperty(world, "IsPaused"),
			GetFieldOrProperty(world, "GamePaused"),
			GetFieldOrProperty(world, "isPause"),
			GetFieldOrProperty(world, "m_bPause"));
		if (pauseValue != null && TryConvertBool(pauseValue, out var paused))
		{
			return paused;
		}
		object speedValue = FirstNonNull(
			GetFieldOrProperty(gameMain, "GameSpeed"),
			GetFieldOrProperty(gameMain, "Speed"),
			GetFieldOrProperty(gameMain, "TimeSpeed"),
			GetFieldOrProperty(gameMain, "PlaySpeed"),
			GetFieldOrProperty(world, "GameSpeed"),
			GetFieldOrProperty(world, "Speed"),
			GetFieldOrProperty(world, "TimeSpeed"),
			GetFieldOrProperty(world, "PlaySpeed"));
		if (speedValue != null && TryConvertFloat(speedValue, out var speed))
		{
			return speed <= 0.001f;
		}
		return false;
	}

	private static string FormatRecordLine(string speaker, string text)
	{
		string text2 = (string.IsNullOrEmpty(speaker) ? "未知角色" : speaker);
		return text2 + "：" + (text ?? "");
	}

	private static string GetGameTimeText()
	{
		object worldInstance = GetWorldInstance();
		double num = ReadDouble(FirstNonNull(GetFieldOrProperty(worldInstance, "DayCount"), GetFieldOrProperty(worldInstance, "dayCount")));
		double num2 = ReadDouble(FirstNonNull(GetFieldOrProperty(worldInstance, "DayHour"), GetFieldOrProperty(worldInstance, "dayHour")));
		double num3 = ReadDouble(FirstNonNull(GetFieldOrProperty(worldInstance, "DaySecond"), GetFieldOrProperty(worldInstance, "daySecond")));
		if (num > 0.0 || num2 > 0.0 || num3 > 0.0)
		{
			int num4 = ((num2 > 0.0) ? ((int)Math.Floor(num2) % 24) : ((int)Math.Floor(num3 / 3600.0) % 24));
			int num5 = ((num3 > 0.0) ? ((int)Math.Floor(num3 % 3600.0 / 60.0)) : 0);
			return "第" + ((int)Math.Floor(num)).ToString(CultureInfo.InvariantCulture) + "天 " + num4.ToString("00", CultureInfo.InvariantCulture) + ":" + num5.ToString("00", CultureInfo.InvariantCulture);
		}
		return DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
	}

	private static string CollectTimeContext()
	{
		object worldInstance = GetWorldInstance();
		object dayHourValue = FirstNonNull(GetFieldOrProperty(worldInstance, "DayHour"), GetFieldOrProperty(worldInstance, "dayHour"));
		if (dayHourValue == null)
		{
			return "";
		}
		int hour = ReadGameHour(dayHourValue);
		return ChineseHourName(hour);
	}

	private static string CollectSeasonContext()
	{
		object worldInstance = GetWorldInstance();
		object weather = GetFieldOrProperty(worldInstance, "Weather");
		string season = FirstNonEmpty(GetDisplayName(Invoke(weather, "GetSeason")), Convert.ToString(Invoke(weather, "GetSeason"), CultureInfo.InvariantCulture), Convert.ToString(GetFieldOrProperty(weather, "Season"), CultureInfo.InvariantCulture));
		return ChineseSeasonName(season);
	}

	private static int ReadGameHour(object dayHourValue)
	{
		double dayHour = ReadDouble(dayHourValue);
		return ((int)Math.Floor(dayHour) % 24 + 24) % 24;
	}

	private static string ChineseHourName(int hour)
	{
		hour = (hour % 24 + 24) % 24;
		if (hour == 23 || hour == 0) return "子时";
		if (hour >= 1 && hour <= 2) return "丑时";
		if (hour >= 3 && hour <= 4) return "寅时";
		if (hour >= 5 && hour <= 6) return "卯时";
		if (hour >= 7 && hour <= 8) return "辰时";
		if (hour >= 9 && hour <= 10) return "巳时";
		if (hour >= 11 && hour <= 12) return "午时";
		if (hour >= 13 && hour <= 14) return "未时";
		if (hour >= 15 && hour <= 16) return "申时";
		if (hour >= 17 && hour <= 18) return "酉时";
		if (hour >= 19 && hour <= 20) return "戌时";
		return "亥时";
	}

	private static string ChineseSeasonName(string season)
	{
		string text = StripRichText(season ?? "").Trim();
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		if (text.IndexOf("春", StringComparison.Ordinal) >= 0 || string.Equals(text, "Spring", StringComparison.OrdinalIgnoreCase))
		{
			return "春季";
		}
		if (text.IndexOf("夏", StringComparison.Ordinal) >= 0 || string.Equals(text, "Summer", StringComparison.OrdinalIgnoreCase))
		{
			return "夏季";
		}
		if (text.IndexOf("秋", StringComparison.Ordinal) >= 0 || string.Equals(text, "Autumn", StringComparison.OrdinalIgnoreCase) || string.Equals(text, "Fall", StringComparison.OrdinalIgnoreCase))
		{
			return "秋季";
		}
		if (text.IndexOf("冬", StringComparison.Ordinal) >= 0 || string.Equals(text, "Winter", StringComparison.OrdinalIgnoreCase))
		{
			return "冬季";
		}
		return text;
	}

	private static string ShowBubbleOnly(object npc, string text, int about)
	{
		return ShowBubbleOnly(npc, text, about, bubbleDisplaySeconds);
	}

	private static string ShowBubbleOnly(object npc, string text, int about, float displaySeconds)
	{
		object obj = TypeByName("Wnd_DialogboxWindow");
		object obj2 = ShowTimedBubble(obj, text, npc, Math.Max(1f, displaySeconds));
		if (obj2 != null)
		{
			return "Wnd_DialogboxWindow.Get timed";
		}
		obj2 = Invoke(obj, "Get", text, npc, about, 0, 0.5f, 0, false);
		if (obj2 == null)
		{
			obj2 = Invoke(obj, "Get", text, npc, 9, 0, 0.5f, 0, false);
			if (obj2 != null)
			{
				return "Wnd_DialogboxWindow.Get fallback-kind";
			}
			suppressMemoryPrefix = true;
			try
			{
				Invoke(npc, "AddMemery", text, about);
			}
			finally
			{
				suppressMemoryPrefix = false;
			}
			return "AddMemery fallback";
		}
		return "Wnd_DialogboxWindow.Get about";
	}

	private static string ShowBubbleOnlyNoMemory(object npc, string text, int about)
	{
		object obj = TypeByName("Wnd_DialogboxWindow");
		object obj2 = ShowTimedBubble(obj, text, npc, bubbleDisplaySeconds);
		if (obj2 != null)
		{
			return "Wnd_DialogboxWindow.Get timed";
		}
		obj2 = Invoke(obj, "Get", text, npc, about, 0, 0.5f, 0, false);
		if (obj2 != null)
		{
			return "Wnd_DialogboxWindow.Get about";
		}
		obj2 = Invoke(obj, "Get", text, npc, 9, 0, 0.5f, 0, false);
		if (obj2 != null)
		{
			return "Wnd_DialogboxWindow.Get fallback-kind";
		}
		return "bubble api unavailable";
	}

	private static object ShowTimedBubble(object dialogType, string text, object npc, float seconds)
	{
		return FirstNonNull(
			Invoke(dialogType, "Get", text, npc, seconds, 0f, 0.5f, 0, true),
			Invoke(dialogType, "Get", text, npc, seconds, 0f, 0.5f, 0, false));
	}

	private static string BuildPartnerSummaryMemory(string partnerName, string summary)
	{
		summary = NormalizeAiOutput(summary);
		if (string.IsNullOrEmpty(summary))
		{
			return "";
		}
		string text = "对" + partnerName + "：";
		if (!summary.StartsWith(text, StringComparison.Ordinal))
		{
			return text + summary;
		}
		return summary;
	}

	private static string BuildMonologuePrompt(object npc, string subtype)
	{
		return BuildMonologuePromptFromData(CaptureMonologuePromptData(npc), subtype);
	}

	private static MonologuePromptData CaptureMonologuePromptData(object npc)
	{
		MonologuePromptData data = new MonologuePromptData();
		data.NpcName = CaptureStep("monologue", "", "", "GetNpcName", delegate { return GetNpcName(npc); });
		data.NpcLabel = CaptureStep("monologue", data.NpcName, "", "FormatNpcPromptName", delegate { return FormatNpcPromptName(npc, includeHumanRace: false); });
		data.Context = CaptureStep("monologue", data.NpcName, "", "BuildReadableEventContext", delegate { return BuildReadableEventContext(npc); });
		data.Identity = CaptureStep("monologue", data.NpcName, "", "CollectIdentityProfile", delegate { return CollectIdentityProfile(npc); });
		data.Stage = CaptureStep("monologue", data.NpcName, "", "CollectGongStage", delegate { return CollectGongStage(npc); });
		data.GongName = CaptureStep("monologue", data.NpcName, "", "CollectGongName", delegate { return CollectGongName(npc); });
		data.ReferenceStatus = CaptureStep("monologue", data.NpcName, "", "CollectNpcReferenceStatus", delegate { return CollectNpcReferenceStatus(npc, null, data.Context); });
		data.Mood = CaptureStep("monologue", data.NpcName, "", "CollectSignificantMoodLabels", delegate { return CollectSignificantMoodLabels(npc); });
		data.Health = CaptureStep("monologue", data.NpcName, "", "CollectHealthSummary", delegate { return CollectHealthSummary(npc); });
		data.Time = CaptureStep("monologue", data.NpcName, "", "CollectTimeContext", delegate { return CollectTimeContext(); });
		data.Season = CaptureStep("monologue", data.NpcName, "", "CollectSeasonContext", delegate { return CollectSeasonContext(); });
		data.NeedsMemory = data.ReferenceStatus != null && data.ReferenceStatus.IsPlayerSectMember && !data.ReferenceStatus.IsJoiner && !data.ReferenceStatus.IsAttacker;
		data.RelatedNpc = CaptureStep("monologue", data.NpcName, "", "CaptureRelatedNpcPromptData", delegate { return CaptureRelatedNpcPromptData(npc, data.Context); });
		data.NearbyPlayers = data.ReferenceStatus != null && data.ReferenceStatus.IsAttacker ? CaptureStep("monologue", data.NpcName, "", "SummarizeNearbyPlayerCharacters", delegate { return SummarizeNearbyPlayerCharacters(npc); }) : "";
		return data;
	}

	private static string BuildMonologuePromptFromData(MonologuePromptData data, string subtype)
	{
		if (data == null)
		{
			return "";
		}
		string npcName = data.NpcName;
		string npcLabel = data.NpcLabel;
		ReadableEventContext context = data.Context;
		string identity = data.Identity;
		string stage = data.Stage;
		string gongName = data.GongName;
		NpcReferenceStatus referenceStatus = data.ReferenceStatus;
		MoodSummary mood = data.Mood;
		string health = data.Health;
		string time = data.Time;
		string season = data.Season;
		if (referenceStatus != null && referenceStatus.IsJoiner)
		{
			return BuildJoinerMonologuePrompt(null, npcName, npcLabel, identity, stage, gongName, referenceStatus, context, health, time, season, subtype);
		}
		if (referenceStatus != null && referenceStatus.IsAttacker)
		{
			return BuildAttackerMonologuePrompt(npcName, npcLabel, identity, stage, gongName, referenceStatus, context, health, time, season, data.RelatedNpc, data.NearbyPlayers);
		}
		StringBuilder stringBuilder = new StringBuilder();
		AppendDailySceneSection(stringBuilder, time, season);
		AppendDailyCharacterSection(stringBuilder, "发言角色", npcLabel, identity, stage, gongName, null, context, mood, health);
		AppendRelatedNpcSection(stringBuilder, data.RelatedNpc);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("# 本次发言背景与写作方向");
		AppendMonologueReferenceDirection(stringBuilder, referenceStatus, npcName);
		if (ContainsAnyIgnoreCase(context?.Summary ?? "", "正在睡觉", "沉睡", "睡觉"))
		{
			stringBuilder.AppendLine("角色正在睡觉，本次只能写成短促、含糊、像梦话一样的自语。");
		}
		if (ContainsAnyIgnoreCase(context?.Summary ?? "", "昏迷", "倒地"))
		{
			stringBuilder.AppendLine("角色处于昏迷或倒地状态，本次只能写成含混低语，不要表现为清醒交流。");
		}
		string monologueEvent = EventTextForPrompt(context);
		Log("PROMPT_EVENT mode=monologue; npc=" + SafeLine(npcName) + "; event=" + SafeLine(monologueEvent) + "; object=" + SafeLine(ReadableEventObjectForLog(context)) + "; summary=" + SafeLine(context == null ? "" : context.Summary));
		if (!string.IsNullOrEmpty(monologueEvent))
		{
			stringBuilder.AppendLine(BuildMonologueDirection(npcName, context, "请根据角色身份、感受和健康情况写一句自然自语，不要像汇报任务。"));
		}
		else
		{
			stringBuilder.AppendLine("请根据角色身份、感受和健康情况，写一句符合此刻处境的自然发言。");
		}
		AppendMonologueJsonOutputRules(stringBuilder);
		stringBuilder.AppendLine("不要改变游戏事实。");
		stringBuilder.AppendLine("不要推进游戏结果。");
		stringBuilder.AppendLine("不要编造未提供的境界、修为阶段或突破进度。");
		stringBuilder.AppendLine("可以自然联系当前状态、情绪、关系或记忆。");
		return stringBuilder.ToString();
	}

	private static string BuildJoinerMonologuePrompt(object npc, string npcName, string npcLabel, string identity, string stage, string gongName, NpcReferenceStatus referenceStatus, ReadableEventContext context, string health, string time, string season, string subtype)
	{
		StringBuilder builder = new StringBuilder();
		AppendDailySceneSection(builder, time, season);
		builder.AppendLine();
		builder.AppendLine("# 发言角色：" + npcLabel);
		AppendIdentityLines(builder, identity);
		AppendMdLine(builder, "境界", stage);
		AppendMdLine(builder, "功法", NormalizeGongNameForStage(stage, gongName));
		AppendMdLine(builder, "健康伤病", health);
		builder.AppendLine();
		builder.AppendLine("# 本次发言背景与写作方向");
		builder.AppendLine(npcName + "是来申请加入玩家门派的人，目前正在等待收留。");
		Log("PROMPT_EVENT mode=joiner-monologue; npc=" + SafeLine(npcName) + "; event=正在申请加入玩家门派; object=; summary=" + SafeLine(context == null ? "" : context.Summary));
		builder.AppendLine("请写一句自然的自言自语，表现出此刻的期待、忐忑、观察或自我打气。");
		builder.AppendLine("不要让角色已经加入门派，也不要推进是否被收留的结果。");
		AppendMonologueJsonOutputRules(builder);
		builder.AppendLine("不要输出解释、角色名或事件类型。");
		builder.AppendLine("不要改变游戏事实。");
		return builder.ToString();
	}

	private static string BuildAttackerMonologuePrompt(string npcName, string npcLabel, string identity, string stage, string gongName, NpcReferenceStatus referenceStatus, ReadableEventContext context, string health, string time, string season, RelatedNpcPromptData relatedNpc, string nearbyPlayers)
	{
		StringBuilder builder = new StringBuilder();
		AppendDailySceneSection(builder, time, season);
		builder.AppendLine();
		builder.AppendLine("# 发言角色：" + npcLabel);
		AppendIdentityLines(builder, identity);
		AppendMdLine(builder, "境界", stage);
		AppendMdLine(builder, "功法", NormalizeGongNameForStage(stage, gongName));
		AppendMdLine(builder, "健康伤病", health);
		AppendRelatedNpcSection(builder, relatedNpc);
		string targetName = relatedNpc == null ? "" : relatedNpc.Label;
		if (string.IsNullOrEmpty(targetName) && !string.IsNullOrEmpty(nearbyPlayers))
		{
			builder.AppendLine();
			builder.AppendLine("# 附近玩家角色");
			builder.AppendLine(nearbyPlayers);
		}
		builder.AppendLine();
		builder.AppendLine("# 本次发言背景与写作方向");
		builder.AppendLine(BuildAttackerBackgroundLine(npcName, referenceStatus));
		string eventText = EventTextForPrompt(context);
		Log("PROMPT_EVENT mode=attacker-monologue; npc=" + SafeLine(npcName) + "; role=" + SafeLine(referenceStatus == null ? "" : referenceStatus.RoleLabel) + "; event=" + SafeLine(eventText) + "; object=" + SafeLine(ReadableEventObjectForLog(context)) + "; summary=" + SafeLine(context == null ? "" : context.Summary));
		if (!string.IsNullOrEmpty(eventText))
		{
			builder.AppendLine(BuildMonologueDirection(npcName, context, "请写一句自然的自言自语，表现出敌意、警惕、狼狈、退意或继续进攻的念头。"));
		}
		else
		{
			builder.AppendLine("请写一句自然的自言自语，表现出敌意、警惕、狼狈、退意或继续进攻的念头。");
		}
		builder.AppendLine("不要让角色改变阵营，不要推进战斗结果。");
		AppendMonologueJsonOutputRules(builder);
		builder.AppendLine("不要输出解释、角色名或事件类型。");
		builder.AppendLine("不要改变游戏事实。");
		return builder.ToString();
	}

	private static void AppendMonologueJsonOutputRules(StringBuilder builder)
	{
		builder.AppendLine("# 输出格式");
		builder.AppendLine("- 只输出一个合法 JSON 对象，不要输出 Markdown 代码块。");
		builder.AppendLine("- line 是角色实际说出口的一句话。");
		builder.AppendLine("{");
		builder.AppendLine("  \"line\": \"...\"");
		builder.AppendLine("}");
	}

	private static string BuildAttackerBackgroundLine(string npcName, NpcReferenceStatus referenceStatus)
	{
		return npcName + "是来进攻玩家门派的袭击者。";
	}

	private static string BuildAttackerDialoguePrompt(string nameA, string nameB, string labelA, string labelB, string identityA, string identityB, string stageA, string stageB, string gongNameA, string gongNameB, NpcReferenceStatus referenceA, NpcReferenceStatus referenceB, ReadableEventContext contextA, ReadableEventContext contextB, string healthA, string healthB, string time, string season, int rounds)
	{
		StringBuilder builder = new StringBuilder();
		AppendDailySceneSection(builder, time, season);
		AppendAttackerDialogueCharacter(builder, labelA, identityA, stageA, gongNameA, contextA, healthA);
		AppendAttackerDialogueCharacter(builder, labelB, identityB, stageB, gongNameB, contextB, healthB);
		builder.AppendLine();
		builder.AppendLine("# 本次对话背景与写作方向");
		builder.AppendLine(nameA + "和" + nameB + "正在进攻玩家门派。");
		string dialogueEvents = BuildDialogueEventDirection(nameA, contextA, nameB, contextB);
		Log("PROMPT_EVENT mode=attacker-dialogue; npc=" + SafeLine(nameA) + "; eventA=" + SafeLine(EventTextForPrompt(contextA)) + "; objectA=" + SafeLine(ReadableEventObjectForLog(contextA)) + "; partner=" + SafeLine(nameB) + "; eventB=" + SafeLine(EventTextForPrompt(contextB)) + "; objectB=" + SafeLine(ReadableEventObjectForLog(contextB)));
		if (!string.IsNullOrEmpty(dialogueEvents))
		{
			builder.AppendLine(BuildDialogueDirection(nameA, contextA, nameB, contextB, "请写一段战斗或行动间隙的自然对话，可以表现警惕、狼狈、退意、试探、互相提醒或继续进攻的念头。"));
		}
		else
		{
			builder.AppendLine("请写一段战斗或行动间隙的自然对话，可以表现警惕、狼狈、退意、试探、互相提醒或继续进攻的念头。");
		}
		builder.AppendLine("不要让任何角色改变阵营，不要推进战斗结果。");
		builder.AppendLine();
		builder.AppendLine("# 输出格式");
		int expectedLines = Math.Max(2, rounds * 2);
		bool needMemoryA = referenceA != null && referenceA.IsPlayerSectMember;
		bool needMemoryB = referenceB != null && referenceB.IsPlayerSectMember;
		int memoryCount = (needMemoryA ? 1 : 0) + (needMemoryB ? 1 : 0);
		builder.AppendLine("- 只输出一个合法 JSON 对象，不要输出 Markdown 代码块。");
		builder.AppendLine("- dialogue 必须包含 " + expectedLines.ToString(CultureInfo.InvariantCulture) + " 条，按两名角色轮流发言。");
		if (memoryCount > 0)
		{
			builder.AppendLine("- memory 只给玩家门派角色写总结记忆，必须包含 " + memoryCount.ToString(CultureInfo.InvariantCulture) + " 条。");
		}
		else
		{
			builder.AppendLine("- 两名角色都不是玩家门派角色，不要输出 memory 字段。");
		}
		builder.AppendLine();
		builder.AppendLine("{");
		builder.AppendLine("  \"dialogue\": [");
		builder.AppendLine("    {\"speaker\": \"" + EscapeJsonString(nameA) + "\", \"line\": \"...\"},");
		builder.AppendLine("    {\"speaker\": \"" + EscapeJsonString(nameB) + "\", \"line\": \"...\"}");
		builder.AppendLine("  ]" + (memoryCount > 0 ? "," : ""));
		if (memoryCount > 0)
		{
			builder.AppendLine("  \"memory\": [");
			List<string> memoryExamples = new List<string>();
			if (needMemoryA)
			{
				memoryExamples.Add("    {\"speaker\": \"" + EscapeJsonString(nameA) + "\", \"summary\": \"...\"}");
			}
			if (needMemoryB)
			{
				memoryExamples.Add("    {\"speaker\": \"" + EscapeJsonString(nameB) + "\", \"summary\": \"...\"}");
			}
			builder.AppendLine(string.Join("," + Environment.NewLine, memoryExamples.ToArray()));
			builder.AppendLine("  ]");
		}
		builder.AppendLine("}");
		builder.AppendLine();
		builder.AppendLine("# 写作要求");
		builder.AppendLine("- 每句对话 " + minDialogueWords.ToString(CultureInfo.InvariantCulture) + " 到 " + maxDialogueWords.ToString(CultureInfo.InvariantCulture) + " 字。");
		builder.AppendLine("- speaker 只能使用上方两个角色名。");
		builder.AppendLine("- line 里不要带角色名前缀。");
		builder.AppendLine("- 不要写成事件旁白或系统提示。");
		builder.AppendLine("- 不要改变游戏事实。");
		builder.AppendLine("- 不要编造未提供的境界、修为阶段或战斗结果。");
		if (memoryCount > 0)
		{
			builder.AppendLine("- 总结记忆用对应玩家门派角色的第一人称，各 " + minSummaryWords.ToString(CultureInfo.InvariantCulture) + " 到 " + maxSummaryWords.ToString(CultureInfo.InvariantCulture) + " 字。");
		}
		return builder.ToString();
	}

	private static void AppendAttackerDialogueCharacter(StringBuilder builder, string name, string identity, string stage, string gongName, ReadableEventContext context, string health)
	{
		builder.AppendLine();
		builder.AppendLine("# 角色：" + name);
		AppendIdentityLines(builder, identity);
		AppendMdLine(builder, "境界", stage);
		AppendMdLine(builder, "功法", NormalizeGongNameForStage(stage, gongName));
		AppendMdLine(builder, "健康伤病", health);
	}

	private static string BuildDialoguePrompt(object npcA, object npcB, string subtype, int rounds)
	{
		return BuildDialoguePromptFromData(CaptureDialoguePromptData(npcA, npcB), subtype, rounds);
	}

	private static string BuildDialogueWritingRequirement(string nameA, ReadableEventContext contextA, string nameB, ReadableEventContext contextB, int expectedLines)
	{
		List<string> parts = new List<string>();
		string eventA = EventTextForPrompt(contextA);
		string eventB = EventTextForPrompt(contextB);
		if (!string.IsNullOrEmpty(nameA) && !string.IsNullOrEmpty(eventA))
		{
			parts.Add(nameA + eventA);
		}
		if (!string.IsNullOrEmpty(nameB) && !string.IsNullOrEmpty(eventB))
		{
			parts.Add(nameB + eventB);
		}
		string situation = parts.Count > 0 ? string.Join("，", parts.ToArray()) : (nameA + "和" + nameB + "正在交谈");
		return "请分别扮演" + nameA + "和" + nameB + "。\n" + situation + "。\n从一人注意到另一人的当前状态开始，让两人用自己的口吻交谈，共" + expectedLines.ToString(CultureInfo.InvariantCulture) + "句；内容只基于上方信息自然展开。";
	}

	private static DialoguePromptData CaptureDialoguePromptData(object npcA, object npcB)
	{
		DialoguePromptData data = new DialoguePromptData();
		data.NpcNameA = CaptureStep("dialogue", "", "", "GetNpcNameA", delegate { return GetNpcName(npcA); });
		data.NpcNameB = CaptureStep("dialogue", data.NpcNameA, "", "GetNpcNameB", delegate { return GetNpcName(npcB); });
		data.ContextA = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "BuildReadableEventContextA", delegate { return BuildReadableEventContext(npcA); });
		data.ContextB = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "BuildReadableEventContextB", delegate { return BuildReadableEventContext(npcB); });
		data.IdentityA = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectIdentityProfileA", delegate { return CollectIdentityProfile(npcA); });
		data.IdentityB = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectIdentityProfileB", delegate { return CollectIdentityProfile(npcB); });
		data.StageA = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectGongStageA", delegate { return CollectGongStage(npcA); });
		data.StageB = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectGongStageB", delegate { return CollectGongStage(npcB); });
		data.GongNameA = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectGongNameA", delegate { return CollectGongName(npcA); });
		data.GongNameB = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectGongNameB", delegate { return CollectGongName(npcB); });
		data.ReferenceA = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectNpcReferenceStatusA", delegate { return CollectNpcReferenceStatus(npcA, npcB, data.ContextA); });
		data.ReferenceB = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectNpcReferenceStatusB", delegate { return CollectNpcReferenceStatus(npcB, npcA, data.ContextB); });
		data.MoodA = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectSignificantMoodLabelsA", delegate { return CollectSignificantMoodLabels(npcA); });
		data.MoodB = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectSignificantMoodLabelsB", delegate { return CollectSignificantMoodLabels(npcB); });
		data.HealthA = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectHealthSummaryA", delegate { return CollectHealthSummary(npcA); });
		data.HealthB = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectHealthSummaryB", delegate { return CollectHealthSummary(npcB); });
		data.Relationship = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectRelationshipSummary", delegate { return CollectRelationshipSummary(npcA, npcB); });
		data.Time = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectTimeContext", delegate { return CollectTimeContext(); });
		data.Season = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectSeasonContext", delegate { return CollectSeasonContext(); });
		bool includeHumanRace = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "ShouldIncludeHumanRaceInPair", delegate { return ShouldIncludeHumanRaceInPair(npcA, npcB); });
		data.NpcLabelA = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "FormatNpcPromptNameA", delegate { return FormatNpcPromptName(npcA, includeHumanRace); });
		data.NpcLabelB = CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "FormatNpcPromptNameB", delegate { return FormatNpcPromptName(npcB, includeHumanRace); });
		data.NeedsMemoryA = data.ReferenceA != null && data.ReferenceA.IsPlayerSectMember && !data.ReferenceA.IsJoiner && !data.ReferenceA.IsAttacker;
		data.NeedsMemoryB = data.ReferenceB != null && data.ReferenceB.IsPlayerSectMember && !data.ReferenceB.IsJoiner && !data.ReferenceB.IsAttacker;
		bool flag = Rng.Next(100) < memoryReferenceChancePercent;
		data.MemoryA = flag ? CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectMemoryA", delegate { return SummarizeRecentGameMemories(CollectRecentGameMemoriesForPartner(npcA, data.NpcNameB)); }) : "";
		data.MemoryB = flag ? CaptureStep("dialogue", data.NpcNameA, data.NpcNameB, "CollectMemoryB", delegate { return SummarizeRecentGameMemories(CollectRecentGameMemoriesForPartner(npcB, data.NpcNameA)); }) : "";
		return data;
	}

	private static string BuildDialoguePromptFromData(DialoguePromptData data, string subtype, int rounds)
	{
		if (data == null)
		{
			return "";
		}
		string npcName = data.NpcNameA;
		string npcName2 = data.NpcNameB;
		ReadableEventContext contextA = data.ContextA;
		ReadableEventContext contextB = data.ContextB;
		string identityA = data.IdentityA;
		string identityB = data.IdentityB;
		string stageA = data.StageA;
		string stageB = data.StageB;
		string gongNameA = data.GongNameA;
		string gongNameB = data.GongNameB;
		NpcReferenceStatus referenceA = data.ReferenceA;
		NpcReferenceStatus referenceB = data.ReferenceB;
		if (referenceA != null && referenceB != null && referenceA.IsAttacker && referenceB.IsAttacker && !referenceA.IsPlayerSectMember && !referenceB.IsPlayerSectMember)
		{
			return BuildAttackerDialoguePrompt(npcName, npcName2, data.NpcLabelA, data.NpcLabelB, identityA, identityB, stageA, stageB, data.GongNameA, data.GongNameB, referenceA, referenceB, contextA, contextB, data.HealthA, data.HealthB, data.Time, data.Season, rounds);
		}
		MoodSummary moodA = data.MoodA;
		MoodSummary moodB = data.MoodB;
		string healthA = data.HealthA;
		string healthB = data.HealthB;
		string relationship = data.Relationship;
		string time = data.Time;
		string season = data.Season;
		string memoryA = data.MemoryA;
		string memoryB = data.MemoryB;
		StringBuilder stringBuilder = new StringBuilder();
		AppendDailySceneSection(stringBuilder, time, season);
		AppendDailyCharacterSection(stringBuilder, "角色", data.NpcLabelA, identityA, stageA, gongNameA, null, contextA, moodA, healthA);
		AppendDailyCharacterSection(stringBuilder, "角色", data.NpcLabelB, identityB, stageB, gongNameB, null, contextB, moodB, healthB);
		AppendDailyMemorySection(stringBuilder, memoryA, memoryB, npcName, npcName2);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("# 写作要求");
		if (!string.IsNullOrEmpty(relationship))
		{
			stringBuilder.AppendLine("双方私人关系：" + relationship + "。");
		}
		AppendDialogueReferenceDirection(stringBuilder, npcName, referenceA, npcName2, referenceB);
		string dialogueEvents = BuildDialogueEventDirection(npcName, contextA, npcName2, contextB);
		Log("PROMPT_EVENT mode=dialogue; npc=" + SafeLine(npcName) + "; eventA=" + SafeLine(EventTextForPrompt(contextA)) + "; objectA=" + SafeLine(ReadableEventObjectForLog(contextA)) + "; partner=" + SafeLine(npcName2) + "; eventB=" + SafeLine(EventTextForPrompt(contextB)) + "; objectB=" + SafeLine(ReadableEventObjectForLog(contextB)));
		int expectedLines = Math.Max(2, rounds * 2);
		bool needMemoryA = data.NeedsMemoryA;
		bool needMemoryB = data.NeedsMemoryB;
		int memoryCount = (needMemoryA ? 1 : 0) + (needMemoryB ? 1 : 0);
		stringBuilder.AppendLine(BuildDialogueWritingRequirement(npcName, contextA, npcName2, contextB, expectedLines));
		stringBuilder.AppendLine("- 每句对话 " + minDialogueWords.ToString(CultureInfo.InvariantCulture) + " 到 " + maxDialogueWords.ToString(CultureInfo.InvariantCulture) + " 字。");
		stringBuilder.AppendLine("- speaker 只能用上方两个角色名，line 不带角色名前缀。");
		if (memoryCount > 0)
		{
			stringBuilder.AppendLine("- 总结记忆用对应玩家门派角色的第一人称，各 " + minSummaryWords.ToString(CultureInfo.InvariantCulture) + " 到 " + maxSummaryWords.ToString(CultureInfo.InvariantCulture) + " 字。");
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("# 输出格式");
		stringBuilder.AppendLine("- 只输出合法 JSON；dialogue 必须包含 " + expectedLines.ToString(CultureInfo.InvariantCulture) + " 条，按两名角色轮流发言。");
		if (memoryCount > 0)
		{
			stringBuilder.AppendLine("- memory 只给玩家门派角色写总结记忆，必须包含 " + memoryCount.ToString(CultureInfo.InvariantCulture) + " 条。");
		}
		else
		{
			stringBuilder.AppendLine("- 两名角色都不是玩家门派角色，不要输出 memory 字段。");
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("{");
		stringBuilder.AppendLine("  \"dialogue\": [");
		stringBuilder.AppendLine("    {\"speaker\": \"" + EscapeJsonString(npcName) + "\", \"line\": \"...\"},");
		stringBuilder.AppendLine("    {\"speaker\": \"" + EscapeJsonString(npcName2) + "\", \"line\": \"...\"}");
		stringBuilder.AppendLine("  ]" + (memoryCount > 0 ? "," : ""));
		if (memoryCount > 0)
		{
			stringBuilder.AppendLine("  \"memory\": [");
			List<string> memoryExamples = new List<string>();
			if (needMemoryA)
			{
				memoryExamples.Add("    {\"speaker\": \"" + EscapeJsonString(npcName) + "\", \"summary\": \"...\"}");
			}
			if (needMemoryB)
			{
				memoryExamples.Add("    {\"speaker\": \"" + EscapeJsonString(npcName2) + "\", \"summary\": \"...\"}");
			}
			stringBuilder.AppendLine(string.Join("," + Environment.NewLine, memoryExamples.ToArray()));
			stringBuilder.AppendLine("  ]");
		}
		stringBuilder.AppendLine("}");
		return stringBuilder.ToString();
	}

	private static void AppendDailySceneSection(StringBuilder builder, string time, string season)
	{
		builder.AppendLine();
		builder.AppendLine("# 场景信息");
		AppendMdLine(builder, "时辰", time);
		AppendMdLine(builder, "季节", season);
	}

	private static void AppendDailyCharacterSection(StringBuilder builder, string title, string name, string identity, string stage, string gongName, NpcReferenceStatus referenceStatus, ReadableEventContext context, MoodSummary mood, string health)
	{
		builder.AppendLine();
		builder.AppendLine("# " + title + "：" + name);
		AppendIdentityLines(builder, identity);
		AppendMdLine(builder, "境界", stage);
		AppendMdLine(builder, "功法", NormalizeGongNameForStage(stage, gongName));
		if (context != null)
		{
			AppendMdLine(builder, "相关事物", context.ThingTargetText);
			AppendMdLine(builder, "所在位置", FirstNonEmpty(context.LocationText, context.PlaceText));
		}
		AppendMoodLines(builder, mood);
		AppendMdLine(builder, "健康伤病", health);
	}

	private static string NormalizeGongNameForStage(string stage, string gongName)
	{
		if (IsMortalStageText(stage))
		{
			return "";
		}
		return gongName;
	}

	private static bool IsMortalStageText(string stage)
	{
		string text = NormalizeInlineText(stage);
		return SameText(text, "凡人") || SameText(text, "无境界") || IsNoneStageText(text);
	}

	private static RelatedNpcPromptData CaptureRelatedNpcPromptData(object speaker, ReadableEventContext context)
	{
		object relatedNpc = context == null ? null : context.NpcTarget;
		if (context == null || relatedNpc == null || object.ReferenceEquals(speaker, relatedNpc))
		{
			return null;
		}
		string relatedName = GetNpcName(relatedNpc);
		if (string.IsNullOrEmpty(relatedName) || SameText(relatedName, "未知角色"))
		{
			return null;
		}
		bool includeHumanRace = !IsHumanNpc(speaker) || !IsHumanNpc(relatedNpc);
		return new RelatedNpcPromptData
		{
			Label = FormatNpcPromptName(relatedNpc, includeHumanRace),
			Identity = CollectIdentityProfile(relatedNpc),
			Stage = CollectGongStage(relatedNpc),
			GongName = CollectGongName(relatedNpc),
			Mood = CollectSignificantMoodLabels(relatedNpc),
			Health = CollectHealthSummary(relatedNpc)
		};
	}

	private static void AppendRelatedNpcSection(StringBuilder builder, RelatedNpcPromptData relatedNpc)
	{
		if (builder == null || relatedNpc == null || string.IsNullOrEmpty(relatedNpc.Label))
		{
			return;
		}
		builder.AppendLine();
		AppendDailyCharacterSection(
			builder,
			"对方角色",
			relatedNpc.Label,
			relatedNpc.Identity,
			relatedNpc.Stage,
			relatedNpc.GongName,
			null,
			null,
			relatedNpc.Mood,
			relatedNpc.Health);
	}

	private static bool IsNpcLikeObject(object obj)
	{
		if (obj == null)
		{
			return false;
		}
		string thingType = NormalizeInlineText(Convert.ToString(GetFieldOrProperty(obj, "ThingType"), CultureInfo.InvariantCulture));
		if (!string.IsNullOrEmpty(thingType) && !SameText(thingType, "Npc"))
		{
			return false;
		}
		string typeName = obj.GetType().FullName ?? "";
		if (string.IsNullOrEmpty(thingType) && typeName.IndexOf("Npc", StringComparison.OrdinalIgnoreCase) < 0)
		{
			return false;
		}
		if (GetFieldOrProperty(obj, "PropertyMgr") == null && GetFieldOrProperty(obj, "FightBody") == null && GetFieldOrProperty(obj, "JobEngine") == null)
		{
			return false;
		}
		string name = GetNpcName(obj);
		return !string.IsNullOrEmpty(name) && !SameText(name, "未知角色");
	}

	private static void AppendMoodLines(StringBuilder builder, MoodSummary mood)
	{
		if (mood == null)
		{
			return;
		}
		AppendMdListLine(builder, "正面感受", mood.Positive);
		AppendMdListLine(builder, "负面感受", mood.Negative);
	}

	private static void AppendDailyMemorySection(StringBuilder builder, string memoryA, string memoryB, string nameA, string nameB)
	{
		bool hasA = IsMeaningfulSummary(memoryA);
		bool hasB = IsMeaningfulSummary(memoryB);
		if (!hasA && !hasB)
		{
			return;
		}
		builder.AppendLine();
		builder.AppendLine("# 相关记忆");
		if (hasA)
		{
			builder.AppendLine(nameA + "关于" + nameB + "：" + memoryA);
		}
		if (hasB)
		{
			builder.AppendLine(nameB + "关于" + nameA + "：" + memoryB);
		}
	}

	private static string EventTextForPrompt(ReadableEventContext context)
	{
		if (context == null || string.IsNullOrEmpty(context.EventText) || !IsMeaningfulSummary(context.EventText))
		{
			return "";
		}
		string eventText = context.EventText;
		if (ContainsAnyIgnoreCase(eventText, "已死亡"))
		{
			return "";
		}
		return eventText;
	}

	private static string ReadableEventObjectForLog(ReadableEventContext context)
	{
		if (context == null)
		{
			return "";
		}
		return FirstNonEmpty(context.NpcTargetName, context.ThingTargetName, context.LocationText, context.ObjectName);
	}

	private static string BuildMonologueDirection(string npcName, ReadableEventContext context, string request)
	{
		string eventText = EventTextForPrompt(context);
		if (string.IsNullOrEmpty(eventText))
		{
			return request;
		}
		string otherName = IsNpcLikeObject(context == null ? null : context.NpcTarget) ? GetNpcName(context.NpcTarget) : "";
		if (!string.IsNullOrEmpty(otherName) && IsCombatEventText(eventText))
		{
			return "本次事件：" + eventText + "。" + request;
		}
		return "本次事件：" + eventText + "。" + request;
	}

	private static bool IsCombatEventText(string eventText)
	{
		return ContainsAnyIgnoreCase(eventText, "交战", "战斗", "施放", "攻击", "迎敌");
	}

	private static string BuildDialogueEventDirection(string nameA, ReadableEventContext contextA, string nameB, ReadableEventContext contextB)
	{
		List<string> parts = new List<string>();
		string eventA = EventTextForPrompt(contextA);
		string eventB = EventTextForPrompt(contextB);
		if (!string.IsNullOrEmpty(eventA))
		{
			parts.Add(nameA + "：" + eventA);
		}
		if (!string.IsNullOrEmpty(eventB))
		{
			parts.Add(nameB + "：" + eventB);
		}
		if (parts.Count == 0)
		{
			return "";
		}
		return string.Join("；", parts.ToArray());
	}

	private static string BuildDialogueDirection(string nameA, ReadableEventContext contextA, string nameB, ReadableEventContext contextB, string request)
	{
		string eventA = EventTextForPrompt(contextA);
		string eventB = EventTextForPrompt(contextB);
		List<string> parts = new List<string>();
		if (!string.IsNullOrEmpty(eventA))
		{
			parts.Add(nameA + "：" + eventA);
		}
		if (!string.IsNullOrEmpty(eventB))
		{
			parts.Add(nameB + "：" + eventB);
		}
		if (parts.Count == 0)
		{
			return request;
		}
		return "本次对话发生时，" + string.Join("；", parts.ToArray()) + "。" + request;
	}

	private static void AppendMdLine(StringBuilder builder, string label, string value)
	{
		if (builder == null || string.IsNullOrEmpty(value) || !IsMeaningfulSummary(value))
		{
			return;
		}
		builder.AppendLine(label + "：" + value);
	}

	private static void AppendMdListLine(StringBuilder builder, string label, string value)
	{
		if (builder == null || string.IsNullOrEmpty(value) || !IsMeaningfulSummary(value))
		{
			return;
		}
		string[] parts = value.Split(new string[] { "\n" }, StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length <= 1)
		{
			AppendMdLine(builder, label, value);
			return;
		}
		builder.AppendLine(label + "：");
		int index = 1;
		foreach (string raw in parts)
		{
			string line = (raw ?? "").Trim();
			if (!string.IsNullOrEmpty(line) && IsMeaningfulSummary(line))
			{
				builder.AppendLine("  " + index.ToString(CultureInfo.InvariantCulture) + ". " + line);
				index++;
			}
		}
	}

	private static void AppendIdentityLines(StringBuilder builder, string identity)
	{
		if (builder == null || string.IsNullOrEmpty(identity) || !IsMeaningfulSummary(identity))
		{
			return;
		}
		string[] lines = identity.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
		foreach (string raw in lines)
		{
			string line = (raw ?? "").Trim();
			if (!string.IsNullOrEmpty(line) && IsMeaningfulSummary(line))
			{
				if (line == "特性：" || Regex.IsMatch(line, "^\\d+\\.\\s+"))
				{
					builder.AppendLine(line);
				}
				else
				{
					builder.AppendLine("- " + line);
				}
			}
		}
	}

	private static bool IsMeaningfulSummary(string value)
	{
		if (string.IsNullOrEmpty(value))
		{
			return false;
		}
		string text = value.Trim();
		return text.Length > 0 && !SameText(text, "none") && !SameText(text, "无") && !SameText(text, "未知");
	}

	private static DialogueDraft ParseDialogueDraft(string output, string nameA, string nameB, int expectedLines)
	{
		DialogueDraft jsonDraft = ParseDialogueDraftJson(output, nameA, nameB, expectedLines);
		if (jsonDraft.Lines.Count > 0 || !string.IsNullOrEmpty(jsonDraft.SummaryA) || !string.IsNullOrEmpty(jsonDraft.SummaryB))
		{
			return jsonDraft;
		}
		DialogueDraft dialogueDraft = new DialogueDraft();
		if (string.IsNullOrEmpty(output))
		{
			return dialogueDraft;
		}
		string[] array = Regex.Split(output, "\\r?\\n");
		string[] array2 = array;
		foreach (string text in array2)
		{
			string text2 = StripRichText(text ?? "").Trim();
			if (!string.IsNullOrEmpty(text2))
			{
				if (TryExtractNamedLine(text2, nameA + "总结", out var value) || TryExtractNamedLine(text2, nameA + "记忆", out value))
				{
					dialogueDraft.SummaryA = NormalizeAiOutput(value);
				}
				else if (TryExtractNamedLine(text2, nameB + "总结", out value) || TryExtractNamedLine(text2, nameB + "记忆", out value))
				{
					dialogueDraft.SummaryB = NormalizeAiOutput(value);
				}
				else if ((TryExtractNamedLine(text2, nameA, out value) || TryExtractNamedLine(text2, nameB, out value)) && dialogueDraft.Lines.Count < expectedLines)
				{
					dialogueDraft.Lines.Add(NormalizeAiOutput(value));
				}
			}
		}
		if (string.IsNullOrEmpty(dialogueDraft.SummaryA))
		{
			dialogueDraft.SummaryA = NormalizeAiOutput(ExtractLineValue(output, "A记忆:"));
		}
		if (string.IsNullOrEmpty(dialogueDraft.SummaryB))
		{
			dialogueDraft.SummaryB = NormalizeAiOutput(ExtractLineValue(output, "B记忆:"));
		}
		return dialogueDraft;
	}

	private static string ParseMonologueLine(string output)
	{
		if (string.IsNullOrEmpty(output))
		{
			return "";
		}
		string json = ExtractFirstJsonObject(output);
		if (!string.IsNullOrEmpty(json))
		{
			json = SanitizeJsonLikeText(json);
			string line = NormalizeAiOutput(FirstNonEmpty(ExtractJsonRawString(json, "line"), ExtractJsonRawString(json, "text"), ExtractJsonRawString(json, "speech")));
			return line;
		}
		return NormalizeAiOutput(output);
	}

	private static DialogueDraft ParseDialogueDraftJson(string output, string nameA, string nameB, int expectedLines)
	{
		DialogueDraft draft = new DialogueDraft();
		string json = ExtractFirstJsonObject(output);
		if (string.IsNullOrEmpty(json))
		{
			return draft;
		}
		json = SanitizeJsonLikeText(json);
		string dialogueArray = ExtractJsonArrayBody(json, "dialogue");
		if (!string.IsNullOrEmpty(dialogueArray))
		{
			foreach (string item in ExtractJsonObjectItems(dialogueArray))
			{
				if (draft.Lines.Count >= expectedLines)
				{
					break;
				}
				string speaker = NormalizeAiOutput(ExtractJsonRawString(item, "speaker"));
				string line = NormalizeAiOutput(ExtractJsonRawString(item, "line"));
				if (string.IsNullOrEmpty(line))
				{
					line = NormalizeAiOutput(ExtractJsonRawString(item, "text"));
				}
				if (string.IsNullOrEmpty(line))
				{
					continue;
				}
				string expectedSpeaker = draft.Lines.Count % 2 == 0 ? nameA : nameB;
				if (!SameText(speaker, expectedSpeaker))
				{
					continue;
				}
				draft.Lines.Add(line);
			}
		}
		string memoryArray = ExtractJsonArrayBody(json, "memory");
		if (!string.IsNullOrEmpty(memoryArray))
		{
			foreach (string item in ExtractJsonObjectItems(memoryArray))
			{
				string speaker = NormalizeAiOutput(ExtractJsonRawString(item, "speaker"));
				string summary = NormalizeAiOutput(FirstNonEmpty(ExtractJsonRawString(item, "summary"), ExtractJsonRawString(item, "memory"), ExtractJsonRawString(item, "text")));
				if (string.IsNullOrEmpty(summary))
				{
					continue;
				}
				if (SameText(speaker, nameA))
				{
					draft.SummaryA = summary;
				}
				else if (SameText(speaker, nameB))
				{
					draft.SummaryB = summary;
				}
			}
		}
		string memoryObject = ExtractJsonObjectBody(json, "memory");
		if (!string.IsNullOrEmpty(memoryObject))
		{
			if (string.IsNullOrEmpty(draft.SummaryA))
			{
				draft.SummaryA = NormalizeAiOutput(FirstNonEmpty(ExtractJsonRawString(memoryObject, nameA), ExtractJsonRawString(memoryObject, "A"), ExtractJsonRawString(memoryObject, "speakerA")));
			}
			if (string.IsNullOrEmpty(draft.SummaryB))
			{
				draft.SummaryB = NormalizeAiOutput(FirstNonEmpty(ExtractJsonRawString(memoryObject, nameB), ExtractJsonRawString(memoryObject, "B"), ExtractJsonRawString(memoryObject, "speakerB")));
			}
		}
		return draft;
	}

	private static string ExtractFirstJsonObject(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		Match codeBlock = Regex.Match(text, "```(?:json)?\\s*(?<json>\\{.*?\\})\\s*```", RegexOptions.IgnoreCase | RegexOptions.Singleline);
		if (codeBlock.Success)
		{
			return codeBlock.Groups["json"].Value.Trim();
		}
		int start = text.IndexOf('{');
		if (start < 0)
		{
			return "";
		}
		bool inString = false;
		bool escaped = false;
		int depth = 0;
		for (int i = start; i < text.Length; i++)
		{
			char c = text[i];
			if (escaped)
			{
				escaped = false;
				continue;
			}
			if (c == '\\' && inString)
			{
				escaped = true;
				continue;
			}
			if (c == '"')
			{
				inString = !inString;
				continue;
			}
			if (inString)
			{
				continue;
			}
			if (c == '{')
			{
				depth++;
			}
			else if (c == '}')
			{
				depth--;
				if (depth == 0)
				{
					return text.Substring(start, i - start + 1).Trim();
				}
			}
		}
		return "";
	}

	private static string SanitizeJsonLikeText(string json)
	{
		string text = (json ?? "").Trim();
		text = text.Replace('“', '"').Replace('”', '"');
		text = Regex.Replace(text, ",\\s*(?=[}\\]])", "");
		return text;
	}

	private static string ExtractJsonArrayBody(string json, string key)
	{
		if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key))
		{
			return "";
		}
		Match match = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\\[", RegexOptions.IgnoreCase);
		if (!match.Success)
		{
			return "";
		}
		int start = match.Index + match.Length;
		int end = FindMatchingBracket(json, start - 1, '[', ']');
		return end > start ? json.Substring(start, end - start) : "";
	}

	private static List<string> ExtractJsonObjectItems(string arrayBody)
	{
		List<string> items = new List<string>();
		if (string.IsNullOrEmpty(arrayBody))
		{
			return items;
		}
		int index = 0;
		while (index < arrayBody.Length)
		{
			int start = arrayBody.IndexOf('{', index);
			if (start < 0)
			{
				break;
			}
			int end = FindMatchingBracket(arrayBody, start, '{', '}');
			if (end <= start)
			{
				break;
			}
			items.Add(arrayBody.Substring(start, end - start + 1));
			index = end + 1;
		}
		return items;
	}

	private static int FindMatchingBracket(string text, int openIndex, char open, char close)
	{
		if (string.IsNullOrEmpty(text) || openIndex < 0 || openIndex >= text.Length || text[openIndex] != open)
		{
			return -1;
		}
		bool inString = false;
		bool escaped = false;
		int depth = 0;
		for (int i = openIndex; i < text.Length; i++)
		{
			char c = text[i];
			if (escaped)
			{
				escaped = false;
				continue;
			}
			if (c == '\\' && inString)
			{
				escaped = true;
				continue;
			}
			if (c == '"')
			{
				inString = !inString;
				continue;
			}
			if (inString)
			{
				continue;
			}
			if (c == open)
			{
				depth++;
			}
			else if (c == close)
			{
				depth--;
				if (depth == 0)
				{
					return i;
				}
			}
		}
		return -1;
	}

	private static bool TryExtractNamedLine(string line, string label, out string value)
	{
		value = "";
		if (string.IsNullOrEmpty(line) || string.IsNullOrEmpty(label))
		{
			return false;
		}
		string text = line.TrimStart('-', '—', ' ', '\t');
		string[] array = new string[2] { "：", ":" };
		for (int i = 0; i < array.Length; i++)
		{
			string text2 = label + array[i];
			if (text.StartsWith(text2, StringComparison.Ordinal))
			{
				value = text.Substring(text2.Length).Trim();
				return !string.IsNullOrEmpty(value);
			}
		}
		return false;
	}

	private static DialogueDraft BuildFallbackDialogue(object npcA, object npcB, string subtype)
	{
		string npcName = GetNpcName(npcA);
		string npcName2 = GetNpcName(npcB);
		DialogueDraft dialogueDraft = new DialogueDraft();
		dialogueDraft.Lines.Add("我刚才忽然有些话想说，正好你在旁边。");
		dialogueDraft.Lines.Add("我也正想歇一歇，听你说两句倒也无妨。");
		dialogueDraft.Lines.Add("这日子总是忙忙碌碌，偶尔说出口，心里也轻些。");
		dialogueDraft.Lines.Add("那就记下吧，免得过后又被杂事冲散了。");
		dialogueDraft.SummaryA = "我和" + npcName2 + "说了几句" + subtype + "的话，虽然不算什么大事，心里却稍微松动了一些。";
		dialogueDraft.SummaryB = npcName + "找我说了几句" + subtype + "的话，我听着他的意思，也把这片刻交谈记了下来。";
		return dialogueDraft;
	}

	private static string FormatDialogueDraft(DialogueDraft draft)
	{
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < draft.Lines.Count; i++)
		{
			stringBuilder.AppendLine(((i % 2 == 0) ? "A" : "B") + (i / 2 + 1).ToString(CultureInfo.InvariantCulture) + ":" + draft.Lines[i]);
		}
		stringBuilder.AppendLine("发言者一总结:" + draft.SummaryA);
		stringBuilder.AppendLine("发言者二总结:" + draft.SummaryB);
		return stringBuilder.ToString();
	}

	private static string ExtractLineValue(string text, string label)
	{
		Match match = Regex.Match(text ?? "", Regex.Escape(label) + "\\s*(.+)");
		if (!match.Success)
		{
			return "";
		}
		return match.Groups[1].Value.Trim();
	}

	private static string RandomMonologueSubtype()
	{
		string[] array = new string[5] { "日常", "情绪", "修行", "劳作", "胡思乱想" };
		return array[Rng.Next(array.Length)];
	}

	private static string RandomDialogueSubtype()
	{
		string[] array = new string[6] { "闲聊", "关心", "吐槽", "请教", "鼓励", "争执" };
		return array[Rng.Next(array.Length)];
	}

	private static void AppendPromptSection(StringBuilder builder, string title, string value)
	{
		if (builder == null || string.IsNullOrEmpty(value))
		{
			return;
		}
		builder.AppendLine();
		builder.AppendLine("# " + title);
		builder.AppendLine("- " + value);
	}

	private static TimedEventSelection ChooseTimedDailyEvent(object speaker, List<NearbyNpc> nearby, int traceId = 0)
	{
		float totalStart = PerfTraceNow();
		float contextStart = PerfTraceNow();
		ReadableEventContext context = BuildReadableEventContext(speaker);
		RecordPerfTrace(traceId, "select", "BuildSpeakerEventContext", contextStart, 8f, "npc=" + SafeLine(GetNpcName(speaker)));
		float stateStart = PerfTraceNow();
		bool nonAwake = IsSleepLikeContext(context) || IsUnconsciousLikeContext(context);
		RecordPerfTrace(traceId, "select", "CheckSpeakerSleepContext", stateStart, 6f, "npc=" + SafeLine(GetNpcName(speaker)) + "; nonAwake=" + nonAwake.ToString());
		float targetStart = PerfTraceNow();
		DailyTalkTarget target = ChooseDailyTalkTarget(speaker, nearby, traceId);
		RecordPerfTrace(traceId, "select", "ChooseDailyTalkTarget", targetStart, 8f, "npc=" + SafeLine(GetNpcName(speaker)) + "; nearby=" + (nearby == null ? 0 : nearby.Count).ToString(CultureInfo.InvariantCulture) + "; result=" + SafeLine(target == null ? "none" : target.Kind));
		if (!nonAwake && target != null && target.Kind == "companion" && target.Partner != null)
		{
			RecordPerfTrace(traceId, "select", "ChooseTimedDailyEventTotal", totalStart, 8f, "mode=companion; npc=" + SafeLine(GetNpcName(speaker)));
			return new TimedEventSelection
			{
				Category = "日常",
				Mode = "companion",
				Subtype = RandomDailyDialogueEvent(),
				Partner = target.Partner,
				Rounds = RandomDialogueRounds()
			};
		}
		RecordPerfTrace(traceId, "select", "ChooseTimedDailyEventTotal", totalStart, 8f, "mode=monologue; npc=" + SafeLine(GetNpcName(speaker)) + "; nonAwake=" + nonAwake.ToString());
		return new TimedEventSelection
		{
			Category = "日常",
			Mode = "monologue",
			Subtype = nonAwake ? "自语-梦话" : RandomDailyMonologueEvent(),
			Rounds = 1
		};
	}

	private static DailyTalkTarget ChooseDailyTalkTarget(object speaker, List<NearbyNpc> nearby, int traceId = 0)
	{
		float totalStart = PerfTraceNow();
		int mono = Math.Max(0, monologueWeight);
		int nearbyCount = nearby == null ? 0 : nearby.Count;
		int companion = nearbyCount > 0 ? Math.Max(0, companionTalkWeight) : 0;
		if (nearbyCount == 0)
		{
			RecordPerfTrace(traceId, "select", "ChooseDailyTalkTargetTotal", totalStart, 6f, "result=monologue; reason=no-nearby");
			return new DailyTalkTarget { Kind = "monologue" };
		}
		int total = mono + companion;
		if (total <= 0)
		{
			RecordPerfTrace(traceId, "select", "ChooseDailyTalkTargetTotal", totalStart, 6f, "result=monologue; reason=no-weight");
			return new DailyTalkTarget { Kind = "monologue" };
		}
		int roll = Rng.Next(total);
		if (roll < mono)
		{
			RecordPerfTrace(traceId, "select", "ChooseDailyTalkTargetTotal", totalStart, 6f, "result=monologue; reason=roll; nearby=" + nearbyCount.ToString(CultureInfo.InvariantCulture));
			return new DailyTalkTarget { Kind = "monologue" };
		}
		roll -= mono;
		if (roll < companion && nearbyCount > 0)
		{
			float partnerStart = PerfTraceNow();
			NearbyNpc partner = ChooseAvailableNearbyPartner(speaker, nearby, traceId);
			RecordPerfTrace(traceId, "select", "ChooseAvailableNearbyPartner", partnerStart, 8f, "npc=" + SafeLine(GetNpcName(speaker)) + "; nearby=" + nearbyCount.ToString(CultureInfo.InvariantCulture) + "; result=" + SafeLine(partner == null ? "none" : partner.Name));
			if (partner != null)
			{
				RecordPerfTrace(traceId, "select", "ChooseDailyTalkTargetTotal", totalStart, 6f, "result=companion; nearby=" + nearbyCount.ToString(CultureInfo.InvariantCulture));
				return new DailyTalkTarget { Kind = "companion", Partner = partner.Npc };
			}
			RecordPerfTrace(traceId, "select", "ChooseDailyTalkTargetTotal", totalStart, 6f, "result=monologue; reason=no-valid-partner; nearby=" + nearbyCount.ToString(CultureInfo.InvariantCulture));
			return new DailyTalkTarget { Kind = "monologue" };
		}
		if (nearbyCount > 0)
		{
			float fallbackStart = PerfTraceNow();
			NearbyNpc partner = ChooseAvailableNearbyPartner(speaker, nearby, traceId);
			RecordPerfTrace(traceId, "select", "ChooseAvailableNearbyPartnerFallback", fallbackStart, 8f, "npc=" + SafeLine(GetNpcName(speaker)) + "; nearby=" + nearbyCount.ToString(CultureInfo.InvariantCulture) + "; result=" + SafeLine(partner == null ? "none" : partner.Name));
			if (partner != null)
			{
				RecordPerfTrace(traceId, "select", "ChooseDailyTalkTargetTotal", totalStart, 6f, "result=companion-fallback; nearby=" + nearbyCount.ToString(CultureInfo.InvariantCulture));
				return new DailyTalkTarget { Kind = "companion", Partner = partner.Npc };
			}
		}
		RecordPerfTrace(traceId, "select", "ChooseDailyTalkTargetTotal", totalStart, 6f, "result=monologue; reason=final");
		return new DailyTalkTarget { Kind = "monologue" };
	}

	private static NearbyNpc ChooseAvailableNearbyPartner(object speaker, List<NearbyNpc> nearby, int traceId)
	{
		if (nearby == null || nearby.Count == 0)
		{
			return null;
		}
		float speakerStatusStart = PerfTraceNow();
		NpcReferenceStatus speakerStatus = CollectNpcPairStatus(speaker);
		RecordPerfTrace(traceId, "select", "CollectSpeakerPairStatus", speakerStatusStart, 8f, "npc=" + SafeLine(GetNpcName(speaker)));
		int count = nearby.Count;
		int start = Rng.Next(count);
		for (int i = 0; i < count; i++)
		{
			NearbyNpc item = nearby[(start + i) % count];
			if (IsAvailableNearbyPartner(speaker, speakerStatus, item, traceId))
			{
				return item;
			}
		}
		return null;
	}

	private static bool IsAvailableNearbyPartner(object speaker, NpcReferenceStatus speakerStatus, NearbyNpc item, int traceId)
	{
		float itemStart = PerfTraceNow();
		string partnerName = item == null ? "" : item.Name;
		if (item == null || item.Npc == null)
		{
			RecordPerfTrace(traceId, "select", "CheckNearbyPartner", itemStart, 12f, "npc=" + SafeLine(GetNpcName(speaker)) + "; partner=" + SafeLine(partnerName) + "; result=skip-null");
			return false;
		}
		float contextStart = PerfTraceNow();
		bool awake = CanAwakeDialogueWithNpcFast(item.Npc);
		RecordPerfTrace(traceId, "select", "CheckNearbyAwakeFast", contextStart, 8f, "npc=" + SafeLine(GetNpcName(speaker)) + "; partner=" + SafeLine(partnerName) + "; result=" + awake.ToString());
		float awakeStart = PerfTraceNow();
		if (!awake)
		{
			RecordPerfTrace(traceId, "select", "CanAwakeNearbyPartner", awakeStart, 8f, "npc=" + SafeLine(GetNpcName(speaker)) + "; partner=" + SafeLine(partnerName) + "; result=false");
			RecordPerfTrace(traceId, "select", "CheckNearbyPartner", itemStart, 12f, "npc=" + SafeLine(GetNpcName(speaker)) + "; partner=" + SafeLine(partnerName) + "; result=skip-state");
			return false;
		}
		RecordPerfTrace(traceId, "select", "CanAwakeNearbyPartner", awakeStart, 8f, "npc=" + SafeLine(GetNpcName(speaker)) + "; partner=" + SafeLine(partnerName) + "; result=true");
		float partnerStatusStart = PerfTraceNow();
		NpcReferenceStatus partnerStatus = CollectNpcPairStatus(item.Npc);
		RecordPerfTrace(traceId, "select", "CollectPartnerPairStatus", partnerStatusStart, 8f, "npc=" + SafeLine(GetNpcName(speaker)) + "; partner=" + SafeLine(partnerName));
		float pairTalkStart = PerfTraceNow();
		bool canPairTalk = CanTimedDailyPairTalk(speakerStatus, partnerStatus);
		RecordPerfTrace(traceId, "select", "CanTimedDailyPairTalk", pairTalkStart, 8f, "npc=" + SafeLine(GetNpcName(speaker)) + "; partner=" + SafeLine(partnerName) + "; result=" + canPairTalk.ToString());
		if (!canPairTalk)
		{
			RecordPerfTrace(traceId, "select", "CheckNearbyPartner", itemStart, 12f, "npc=" + SafeLine(GetNpcName(speaker)) + "; partner=" + SafeLine(partnerName) + "; result=skip-relation");
			return false;
		}
		RecordPerfTrace(traceId, "select", "CheckNearbyPartner", itemStart, 12f, "npc=" + SafeLine(GetNpcName(speaker)) + "; partner=" + SafeLine(partnerName) + "; result=ok");
		return true;
	}

	private static bool CanTimedDailyPairTalk(NpcReferenceStatus speaker, NpcReferenceStatus partner)
	{
		if (speaker == null || partner == null)
		{
			return false;
		}
		if (speaker.IsJoiner || partner.IsJoiner)
		{
			return false;
		}
		if (speaker.IsAttacker || partner.IsAttacker)
		{
			return (speaker.IsAttacker && partner.IsAttacker) || IsPlayerRelatedForDailyPair(speaker) || IsPlayerRelatedForDailyPair(partner);
		}
		if (speaker.IsPlayerSectMember || partner.IsPlayerSectMember)
		{
			return true;
		}
		if (speaker.IsFriendlyExternal || partner.IsFriendlyExternal)
		{
			return speaker.IsFriendlyExternal && partner.IsFriendlyExternal;
		}
		return false;
	}

	private static bool IsPlayerRelatedForDailyPair(NpcReferenceStatus status)
	{
		return status != null && (status.IsPlayerSectMember || status.IsFriendlyExternal || status.Role == NpcWorldRole.SubmittedExternal);
	}

	private static bool ContainsIgnoreCase(string text, string value)
	{
		return !string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(value) && text.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
	}

	private static bool IsSleepLikeContext(ReadableEventContext context)
	{
		string state = NormalizeInlineText((context == null ? "" : context.Summary) + " " + (context == null ? "" : context.WorkText));
		return ContainsAnyIgnoreCase(state, "正在睡觉", "睡觉", "沉睡", "Sleep");
	}

	private static bool IsUnconsciousLikeContext(ReadableEventContext context)
	{
		string state = NormalizeInlineText((context == null ? "" : context.Summary) + " " + (context == null ? "" : context.WorkText));
		return ContainsAnyIgnoreCase(state, "昏迷", "倒地", "Dizzy", "Coma", "Downed");
	}

	private static string RandomDailyDialogueEvent()
	{
		return DailyDialogueEvents[Rng.Next(DailyDialogueEvents.Length)];
	}

	private static string RandomDailyMonologueEvent()
	{
		return DailyMonologueEvents[Rng.Next(DailyMonologueEvents.Length)];
	}

	private static int RandomDialogueRounds()
	{
		int num = Math.Max(1, Math.Min(minDialogueRounds, maxDialogueRounds));
		int num2 = Math.Max(num, Math.Max(minDialogueRounds, maxDialogueRounds));
		return Rng.Next(num, num2 + 1);
	}

	private static bool ShouldSkipOriginal(string plain)
	{
		if (string.IsNullOrEmpty(plain))
		{
			return true;
		}
		switch (plain)
		{
		default:
			return plain.StartsWith("[AI", StringComparison.Ordinal);
		case "是时候离去了":
		case "是时候离去了。":
		case "该离去了":
		case "该离去了。":
		case "是时候离开了":
		case "是时候离开了。":
			return true;
		}
	}

	private static string CallDeepSeek(string system, string prompt, int maxTokens)
	{
		try
		{
			string text = ReadApiKey();
			if (string.IsNullOrEmpty(text))
			{
				lastApiErrorMessage = "API未填写，请进入设置页面填写。";
				LogError("missing DeepSeek API key in config");
				return "";
			}
			apiCalls++;
			ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
			string body = "{\"model\":\"" + EscapeJsonString(deepSeekModel) + "\",\"messages\":[{\"role\":\"system\",\"content\":\"" + EscapeJsonString(system) + "\"},{\"role\":\"user\",\"content\":\"" + EscapeJsonString(prompt) + "\"}],\"thinking\":{\"type\":\"disabled\"},\"max_tokens\":" + maxTokens.ToString(CultureInfo.InvariantCulture) + ",\"stream\":false}";
			string json = PostJsonWithCurlFallback("https://api.deepseek.com/chat/completions", "Authorization", "Bearer " + text, body, apiTimeoutMs);
			string text2 = NormalizeAiOutput(ExtractJsonString(json, "content"));
			lastApiErrorMessage = "";
			Log("AI_CALL provider=DeepSeek; model=" + SafeLine(deepSeekModel) + "; status=ok; call=" + apiCalls.ToString(CultureInfo.InvariantCulture) + "; content=" + SafeLine(text2));
			return text2;
		}
		catch (WebException ex)
		{
			lastApiErrorMessage = HumanizeApiException(ex);
			LogError("AI_CALL provider=DeepSeek; model=" + SafeLine(deepSeekModel) + "; status=failed; error=" + WebExceptionSummary(ex));
			return "";
		}
		catch (Exception ex2)
		{
			lastApiErrorMessage = HumanizeApiException(ex2);
			LogError("AI_CALL provider=DeepSeek; model=" + SafeLine(deepSeekModel) + "; status=failed; error=" + RealExceptionMessage(ex2));
			return "";
		}
	}

	private static string PostJson(string url, string headerName, string headerValue, string body, int timeoutMs)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(body);
		HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
		request.Method = "POST";
		request.ContentType = "application/json";
		request.Accept = "application/json";
		if (!string.IsNullOrEmpty(headerName))
		{
			request.Headers[headerName] = headerValue ?? "";
		}
		request.Timeout = Math.Max(1000, timeoutMs);
		request.ReadWriteTimeout = Math.Max(1000, timeoutMs);
		request.ContentLength = bytes.Length;
		using (Stream stream = request.GetRequestStream())
		{
			stream.Write(bytes, 0, bytes.Length);
		}
		using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
		using (Stream responseStream = response.GetResponseStream())
		using (StreamReader reader = new StreamReader(responseStream ?? Stream.Null, Encoding.UTF8))
		{
			return reader.ReadToEnd();
		}
	}

	private static string CallAi(string system, string prompt, int maxTokens)
	{
		string provider = NormalizeProvider(activeProvider);
		if (provider == "DeepSeek")
		{
			return CallDeepSeek(system, prompt, maxTokens);
		}
		if (provider == "MIMO_PLAN")
		{
			return CallMimo(mimoPlanBaseUrl, mimoPlanApiKey, mimoPlanModel, system, prompt, maxTokens, "MIMO_PLAN");
		}
		if (provider == "MIMO_TOKEN")
		{
			return CallMimo("https://api.xiaomimimo.com/v1", mimoTokenApiKey, mimoTokenModel, system, prompt, maxTokens, "MIMO_TOKEN");
		}
		lastApiErrorMessage = "当前 AI 供应商不支持，请重新选择。";
		LogError("AI provider unsupported: " + SafeLine(provider));
		return "";
	}

	private static string ApplyUserPromptPrefix(string prompt)
	{
		string prefix = NormalizePromptPrefix(userPromptPrefix);
		if (string.IsNullOrEmpty(prefix))
		{
			return prompt ?? "";
		}
		return prefix + Environment.NewLine + Environment.NewLine + (prompt ?? "");
	}

	private static string NormalizePromptPrefix(string value)
	{
		string text = (value ?? "").Trim();
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		return "# 用户提示词" + Environment.NewLine + text;
	}

	private static string CallMimo(string baseUrl, string apiKey, string model, string system, string prompt, int maxTokens, string providerLabel)
	{
		try
		{
			if (string.IsNullOrEmpty(apiKey))
			{
				lastApiErrorMessage = "API未填写，请进入设置页面填写。";
				LogError("missing " + providerLabel + " API key in config");
				return "";
			}
			apiCalls++;
			ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
			string url = NormalizeBaseUrl(baseUrl, "https://api.xiaomimimo.com/v1") + "/chat/completions";
			string body = "{\"model\":\"" + EscapeJsonString(model) + "\",\"messages\":[{\"role\":\"system\",\"content\":\"" + EscapeJsonString(system) + "\"},{\"role\":\"user\",\"content\":\"" + EscapeJsonString(prompt) + "\"}],\"max_completion_tokens\":" + maxTokens.ToString(CultureInfo.InvariantCulture) + ",\"temperature\":1.0,\"top_p\":0.95,\"stream\":false,\"thinking\":{\"type\":\"disabled\"}}";
			string json = PostJsonViaCurl(url, "api-key", apiKey, body, apiTimeoutMs);
			string text = NormalizeAiOutput(ExtractJsonString(json, "content"));
			lastApiErrorMessage = "";
			Log("AI_CALL provider=" + SafeLine(providerLabel) + "; model=" + SafeLine(model) + "; status=ok; call=" + apiCalls.ToString(CultureInfo.InvariantCulture) + "; content=" + SafeLine(text));
			return text;
		}
		catch (WebException ex)
		{
			lastApiErrorMessage = HumanizeApiException(ex);
			LogError("AI_CALL provider=" + SafeLine(providerLabel) + "; model=" + SafeLine(model) + "; status=failed; error=" + WebExceptionSummary(ex));
			return "";
		}
		catch (Exception ex2)
		{
			lastApiErrorMessage = HumanizeApiException(ex2);
			LogError("AI_CALL provider=" + SafeLine(providerLabel) + "; model=" + SafeLine(model) + "; status=failed; error=" + RealExceptionMessage(ex2));
			return "";
		}
	}

	private static string PostJsonWithCurlFallback(string url, string headerName, string headerValue, string body, int timeoutMs)
	{
		try
		{
			return PostJson(url, headerName, headerValue, body, timeoutMs);
		}
		catch (Exception ex)
		{
			string message = RealExceptionMessage(ex);
			if (message.IndexOf("authentication or decryption", StringComparison.OrdinalIgnoreCase) < 0 && message.IndexOf("SendFailure", StringComparison.OrdinalIgnoreCase) < 0)
			{
				throw;
			}
			LogError("HTTP TLS failed, retrying via curl: " + message);
			return PostJsonViaCurl(url, headerName, headerValue, body, timeoutMs);
		}
	}

	private static string PostJsonViaCurl(string url, string headerName, string headerValue, string body, int timeoutMs)
	{
		string path = Path.Combine(Path.GetTempPath(), "aimemory-mimo-" + Guid.NewGuid().ToString("N") + ".json");
		try
		{
			File.WriteAllText(path, body, new UTF8Encoding(false));
			System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo();
			psi.FileName = "curl.exe";
			psi.Arguments = "-sS -w \"\\nHTTP_STATUS:%{http_code}\" -X POST \"" + url.Replace("\"", "\\\"") + "\" -H \"" + headerName.Replace("\"", "\\\"") + ": " + headerValue.Replace("\"", "\\\"") + "\" -H \"Content-Type: application/json\" -H \"Accept: application/json\" --data-binary \"@" + path.Replace("\"", "\\\"") + "\"";
			psi.UseShellExecute = false;
			psi.RedirectStandardOutput = true;
			psi.RedirectStandardError = true;
			psi.CreateNoWindow = true;
			using (System.Diagnostics.Process process = System.Diagnostics.Process.Start(psi))
			{
				if (process == null)
				{
					throw new Exception("curl start failed");
				}
				if (!process.WaitForExit(Math.Max(1000, timeoutMs)))
				{
					try { process.Kill(); } catch {}
					throw new TimeoutException("curl timeout");
				}
				string output = process.StandardOutput.ReadToEnd();
				string error = process.StandardError.ReadToEnd();
				if (process.ExitCode != 0)
				{
					throw new Exception("curl failed; code=" + process.ExitCode.ToString(CultureInfo.InvariantCulture) + "; error=" + SafeLine(error));
				}
				if (string.IsNullOrEmpty(output))
				{
					throw new Exception("curl returned empty response; error=" + SafeLine(error));
				}
				string marker = "\nHTTP_STATUS:";
				int markerIndex = output.LastIndexOf(marker, StringComparison.Ordinal);
				if (markerIndex < 0)
				{
					marker = "\r\nHTTP_STATUS:";
					markerIndex = output.LastIndexOf(marker, StringComparison.Ordinal);
				}
				if (markerIndex >= 0)
				{
					string json = output.Substring(0, markerIndex);
					string statusText = output.Substring(markerIndex + marker.Length).Trim();
					if (int.TryParse(statusText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var statusCode) && (statusCode < 200 || statusCode >= 300))
					{
						throw new Exception("HTTP code=" + statusCode.ToString(CultureInfo.InvariantCulture) + "; body=" + SafeLine(json));
					}
					return json;
				}
				return output;
			}
		}
		finally
		{
			try
			{
				if (File.Exists(path)) File.Delete(path);
			}
			catch
			{
			}
		}
	}

	private static string ApiFailureText()
	{
		string text = (string.IsNullOrEmpty(lastApiErrorMessage) ? "AI调用失败，未写入游戏。" : lastApiErrorMessage);
		return FormatRecordLine("系统", text);
	}

	private static string HumanizeApiException(Exception ex)
	{
		string text = RealExceptionMessage(ex);
		switch (ExtractHttpCode(text))
		{
		case 400:
			return "API请求格式错误，请检查模型名或请求参数。";
		case 401:
			return "API密钥无效或已过期，请在设置页面重新填写。";
		case 402:
			return "API账户余额不足，请充值后再使用。";
		case 422:
			return "API参数不合法，请检查模型或提示词设置。";
		case 429:
			return "API请求过于频繁，已达到速率限制，请稍后再试。";
		case 500:
			return "DeepSeek服务器故障，请稍后再试。";
		case 503:
			return "DeepSeek服务器繁忙，请稍后再试。";
		default:
			if (ex is TimeoutException)
			{
				return "API请求超时，请检查网络或调大超时时间。";
			}
			if (text.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return "API请求超时，请检查网络或调大超时时间。";
			}
			return "API调用失败：" + text;
		}
	}

	private static int ExtractHttpCode(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return 0;
		}
		Match match = Regex.Match(text, "code=([0-9]{3})");
		if (!match.Success)
		{
			match = Regex.Match(text, "HTTP[^0-9]*([0-9]{3})", RegexOptions.IgnoreCase);
		}
		if (!match.Success || !int.TryParse(match.Groups[1].Value, out var result))
		{
			return 0;
		}
		return result;
	}

	private static string ReadApiKey()
	{
		if (!string.IsNullOrEmpty(deepSeekApiKey))
		{
			return deepSeekApiKey.Trim();
		}
		return "";
	}

	private static string ExtractJsonString(string json, string propertyName)
	{
		if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(propertyName))
		{
			return "";
		}
		Match match = Regex.Match(json, "\"" + Regex.Escape(propertyName) + "\"\\s*:\\s*\"((?:\\\\.|[^\"])*)\"");
		if (!match.Success)
		{
			return "";
		}
		return UnescapeJsonString(match.Groups[1].Value);
	}

	private static string EscapeJsonString(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in text)
		{
			switch (c)
			{
			case '\\':
				stringBuilder.Append("\\\\");
				continue;
			case '"':
				stringBuilder.Append("\\\"");
				continue;
			case '\n':
				stringBuilder.Append("\\n");
				continue;
			case '\r':
				stringBuilder.Append("\\r");
				continue;
			case '\t':
				stringBuilder.Append("\\t");
				continue;
			}
			if (c < ' ')
			{
				StringBuilder stringBuilder2 = stringBuilder.Append("\\u");
				int num = c;
				stringBuilder2.Append(num.ToString("x4", CultureInfo.InvariantCulture));
			}
			else
			{
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.ToString();
	}

	private static string UnescapeJsonString(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			if (c != '\\' || i + 1 >= text.Length)
			{
				stringBuilder.Append(c);
				continue;
			}
			char c2 = text[++i];
			switch (c2)
			{
			case 'n':
				stringBuilder.Append('\n');
				break;
			case 'r':
				stringBuilder.Append('\r');
				break;
			case 't':
				stringBuilder.Append('\t');
				break;
			case '"':
			case '/':
			case '\\':
				stringBuilder.Append(c2);
				break;
			case 'u':
				if (i + 4 < text.Length)
				{
					string s = text.Substring(i + 1, 4);
					if (int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result))
					{
						stringBuilder.Append((char)result);
						i += 4;
					}
				}
				break;
			}
		}
		return stringBuilder.ToString();
	}

	private static List<NearbyNpc> CollectNearbyNpcs(object npc)
	{
		return CollectNearbyNpcs(npc, 0);
	}

	private static List<NearbyNpc> CollectNearbyNpcs(object npc, int traceId)
	{
		float totalStart = PerfTraceNow();
		List<NearbyNpc> list = new List<NearbyNpc>();
		int npcKey = GetNpcKey(npc);
		HashSet<int> hashSet = new HashSet<int>();
		bool requireNearbyKeys = nearbyRadius > 0;
		bool gotNearbyKeys = !requireNearbyKeys;
		if (npcKey != 0 && requireNearbyKeys)
		{
			float aroundStart = PerfTraceNow();
			object worldInstance = GetWorldInstance();
			object fieldOrProperty = GetFieldOrProperty(worldInstance, "map");
			object obj = Invoke(fieldOrProperty, "GetAroundKey", npcKey, nearbyRadius);
			if (obj is IEnumerable enumerable)
			{
				foreach (object item in enumerable)
				{
					if (TryConvertInt(item, out var result))
					{
						hashSet.Add(result);
					}
				}
				gotNearbyKeys = true;
			}
			RecordPerfTrace(traceId, "select", "GetAroundKey", aroundStart, 8f, "npc=" + SafeLine(GetNpcName(npc)) + "; radius=" + nearbyRadius.ToString(CultureInfo.InvariantCulture) + "; keys=" + hashSet.Count.ToString(CultureInfo.InvariantCulture));
		}
		if (requireNearbyKeys && !gotNearbyKeys)
		{
			Log("NEARBY_SKIP reason=around-key-unavailable; npc=" + SafeLine(GetNpcName(npc)) + "; radius=" + nearbyRadius.ToString(CultureInfo.InvariantCulture));
			return list;
		}
		float candidateStart = PerfTraceNow();
		List<DialogueCandidate> candidates = GetDialogueCandidates(traceId);
		RecordPerfTrace(traceId, "select", "GetDialogueCandidatesForNearby", candidateStart, 8f, "npc=" + SafeLine(GetNpcName(npc)) + "; candidates=" + candidates.Count.ToString(CultureInfo.InvariantCulture));
		float filterStart = PerfTraceNow();
		int checkedCandidates = 0;
		bool reachedLimit = false;
		foreach (DialogueCandidate item2 in candidates)
		{
			checkedCandidates++;
			if (item2 == null || item2.Npc == null || object.ReferenceEquals(item2.Npc, npc))
			{
				continue;
			}
			int npcKey2 = item2.Key;
			if (!requireNearbyKeys || (npcKey2 != 0 && hashSet.Contains(npcKey2)))
			{
				list.Add(new NearbyNpc
				{
					Npc = item2.Npc,
					Name = item2.Name,
					Context = null
				});
				if (list.Count >= 8)
				{
					reachedLimit = true;
					break;
				}
			}
		}
		RecordPerfTrace(traceId, "select", "FilterNearbyCandidates", filterStart, 8f, "npc=" + SafeLine(GetNpcName(npc)) + "; candidates=" + candidates.Count.ToString(CultureInfo.InvariantCulture) + "; checked=" + checkedCandidates.ToString(CultureInfo.InvariantCulture) + "; nearby=" + list.Count.ToString(CultureInfo.InvariantCulture) + "; limit=" + reachedLimit.ToString());
		RecordPerfTrace(traceId, "select", "CollectNearbyNpcsTotal", totalStart, 8f, "npc=" + SafeLine(GetNpcName(npc)) + "; nearby=" + list.Count.ToString(CultureInfo.InvariantCulture));
		return list;
	}

	private static bool CanDialogueWithNpc(object npc)
	{
		if (npc == null)
		{
			return false;
		}
		if (ReadNpcBoolFlag(npc, "IsSmartRace", "SmartRace") || TrySmartRaceProperty(npc))
		{
			return true;
		}
		if (IsHumanNpc(npc))
		{
			return true;
		}
		if (IsYaoguaiOrSpecialRace(npc))
		{
			return true;
		}
		return false;
	}

	private static bool TrySmartRaceProperty(object npc)
	{
		if (npc == null)
		{
			return false;
		}
		object race = GetFieldOrProperty(npc, "Race");
		object raceType = FirstNonNull(GetFieldOrProperty(race, "RaceType"), GetFieldOrProperty(race, "raceType"));
		string text = NormalizeInlineText(Convert.ToString(raceType, CultureInfo.InvariantCulture));
		return ContainsAnyIgnoreCase(text, "Wisdom", "Smart");
	}

	private static bool CanDailyDialogueWithNpc(object npc)
	{
		return CanDialogueWithNpc(npc) && !ShouldSkipNpcForDailyDialogue(npc);
	}

	private static bool IsDeadOrDyingNpc(object npc)
	{
		string rawStatus = CollectNpcLifeStatusFieldsOnly(npc);
		return ContainsAnyIgnoreCase(rawStatus, "已死亡", "死亡", "Dead", "Death", "弥留", "濒死", "NearDeath", "Lingering", "Deadly");
	}

	private static bool ShouldSkipNpcForDailyDialogue(object npc)
	{
		ReadableEventContext context = BuildReadableEventContext(npc);
		return ShouldSkipNpcForDailyDialogue(npc, context);
	}

	private static bool ShouldSkipNpcForDailyDialogue(object npc, ReadableEventContext context)
	{
		string state = NormalizeInlineText((context == null ? "" : context.Summary) + " " + (context == null ? "" : context.WorkText));
		if (ContainsAnyIgnoreCase(state, "外出历练", "历练", "探索", "JobExplore", "JobLeave2Explore"))
		{
			return true;
		}
		if (ContainsAnyIgnoreCase(state, "已死亡"))
		{
			return true;
		}
		return false;
	}

	private static bool ShouldSkipDailySpeakerCandidateFast(object npc)
	{
		if (npc == null)
		{
			return true;
		}
		string rawStatus = CollectNpcLifeStatusFieldsOnly(npc);
		if (ContainsAnyIgnoreCase(rawStatus, "已死亡", "死亡", "Dead", "Death", "弥留", "濒死", "NearDeath", "Lingering", "Deadly"))
		{
			return true;
		}
		string rawState = NormalizeInlineText(FirstNonEmpty(
			rawStatus,
			Convert.ToString(GetFieldOrProperty(GetFieldOrProperty(npc, "JobEngine"), "CurJobName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(GetFieldOrProperty(npc, "JobEngine"), "JobName"), CultureInfo.InvariantCulture)));
		return ContainsAnyIgnoreCase(rawState, "外出历练", "JobExplore", "JobLeave2Explore");
	}

	private static string CollectNpcLifeStatusFieldsOnly(object npc)
	{
		if (npc == null)
		{
			return "";
		}
		object fightBody = GetFieldOrProperty(npc, "FightBody");
		return NormalizeInlineText(FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(npc, "State"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(npc, "CurrentState"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(npc, "LifeState"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(npc, "HealthState"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(npc, "DownState"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(npc, "CurDown"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(npc, "CurState"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(fightBody, "State"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(fightBody, "CurrentState"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(fightBody, "LifeState"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(fightBody, "DownState"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(fightBody, "CurDown"), CultureInfo.InvariantCulture)));
	}

	private static bool CanAwakeDialogueWithNpc(object npc)
	{
		ReadableEventContext context = BuildReadableEventContext(npc);
		return CanAwakeDialogueWithNpc(npc, context);
	}

	private static bool CanAwakeDialogueWithNpc(object npc, ReadableEventContext context)
	{
		return context == null || (!IsSleepLikeContext(context) && !IsUnconsciousLikeContext(context));
	}

	private static bool CanAwakeDialogueWithNpcFast(object npc)
	{
		string state = CollectNpcLifeStatusFieldsOnly(npc);
		return !ContainsAnyIgnoreCase(state, "正在睡觉", "昏迷", "倒地", "弥留", "已死亡", "死亡", "Sleep", "Dizzy", "Coma", "Downed", "Dead", "Death");
	}

	private static bool IsHumanNpc(object npc)
	{
		string raceDefName;
		string raceDisplayName = GetNpcRaceText(npc, out raceDefName);
		return IsHumanRace(raceDefName, raceDisplayName);
	}

	private static bool ShouldIncludeHumanRaceInPair(object npcA, object npcB)
	{
		return !IsHumanNpc(npcA) || !IsHumanNpc(npcB);
	}

	private static string FormatNpcPromptName(object npc, bool includeHumanRace)
	{
		string name = GetNpcName(npc);
		List<string> parts = new List<string>();
		string sex = GetNpcSexDisplayText(npc);
		if (!string.IsNullOrEmpty(sex))
		{
			parts.Add(sex);
		}
		string raceDefName;
		string race = GetNpcRaceText(npc, out raceDefName);
		if (!string.IsNullOrEmpty(race) && (includeHumanRace || !IsHumanRace(raceDefName, race)))
		{
			parts.Add(race);
		}
		if (parts.Count == 0)
		{
			return name;
		}
		return name + "（" + string.Join("，", parts.ToArray()) + "）";
	}

	private static string GetNpcSexDisplayText(object npc)
	{
		string text = NormalizeInlineText(GetNpcSexText(npc));
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		if (text == "1" || SameText(text, "Male") || SameText(text, "Man") || text == "男")
		{
			return "男";
		}
		if (text == "2" || SameText(text, "Female") || SameText(text, "Woman") || text == "女")
		{
			return "女";
		}
		return "";
	}

	private static string GetNpcRaceText(object npc, out string raceDefName)
	{
		object race = GetFieldOrProperty(npc, "Race");
		raceDefName = FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(npc, "RaceDefName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(race, "Name"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(race, "DefName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(race, "Id"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(race, "ID"), CultureInfo.InvariantCulture));
		string display = NormalizeRaceDisplayForPrompt(FirstNonEmpty(GetDisplayName(race), RaceDisplayNameFromDefName(raceDefName)));
		if (string.IsNullOrEmpty(display) && IsHumanRace(raceDefName, display))
		{
			display = "人族";
		}
		return NormalizeInlineText(display);
	}

	private static bool IsYaoguaiOrSpecialRace(object npc)
	{
		string text;
		string text2 = GetNpcRaceText(npc, out text);
		if (!string.IsNullOrEmpty(text) && text.StartsWith("YG", StringComparison.Ordinal))
		{
			return true;
		}
		if (!string.IsNullOrEmpty(text2))
		{
			return text2.EndsWith("妖", StringComparison.Ordinal) || text2.EndsWith("族", StringComparison.Ordinal);
		}
		return false;
	}

	private static string SummarizeNearbyNames(List<NearbyNpc> nearby)
	{
		if (nearby == null || nearby.Count == 0)
		{
			return "";
		}
		List<string> list = new List<string>();
		foreach (NearbyNpc item in nearby)
		{
			if (!string.IsNullOrEmpty(item.Name))
			{
				list.Add(item.Name);
			}
		}
		return string.Join("、", list.ToArray());
	}

	private static string SummarizeNearbyPlayerCharacters(object npc)
	{
		List<NearbyNpc> nearby = CollectNearbyNpcs(npc);
		if (nearby == null || nearby.Count == 0)
		{
			return "";
		}
		List<string> lines = new List<string>();
		foreach (NearbyNpc item in nearby)
		{
			if (item == null || item.Npc == null)
			{
				continue;
			}
			NpcReferenceStatus status = CollectNpcReferenceStatus(item.Npc, npc);
			if (status == null || !status.IsPlayerSectMember || status.IsJoiner)
			{
				continue;
			}
			string name = string.IsNullOrEmpty(item.Name) ? GetNpcName(item.Npc) : item.Name;
			string stage = CollectGongStage(item.Npc);
			if (string.IsNullOrEmpty(stage))
			{
				lines.Add(name);
			}
			else
			{
				lines.Add(name + "（境界：" + stage + "）");
			}
		}
		return string.Join("\n", lines.ToArray());
	}

	private static string SummarizeNearbyAttackers(object npc)
	{
		List<NearbyNpc> nearby = CollectNearbyNpcs(npc);
		if (nearby == null || nearby.Count == 0)
		{
			return "";
		}
		List<string> lines = new List<string>();
		foreach (NearbyNpc item in nearby)
		{
			if (item == null || item.Npc == null)
			{
				continue;
			}
			NpcReferenceStatus status = CollectNpcReferenceStatus(item.Npc, npc);
			if (status == null || !status.IsAttacker)
			{
				continue;
			}
			string name = string.IsNullOrEmpty(item.Name) ? GetNpcName(item.Npc) : item.Name;
			string stage = CollectGongStage(item.Npc);
			if (string.IsNullOrEmpty(stage))
			{
				lines.Add(name);
			}
			else
			{
				lines.Add(name + "（境界：" + stage + "）");
			}
		}
		return string.Join("\n", lines.ToArray());
	}

	private static string CollectHealthSummary(object npc)
	{
		object bodyData = GetFieldOrProperty(GetFieldOrProperty(npc, "PropertyMgr"), "BodyData");
		object damageList = GetFieldOrProperty(bodyData, "m_DamageID");
		if (!(damageList is IEnumerable enumerable) || damageList is string)
		{
			return "";
		}
		Dictionary<string, HealthDamageSummary> byPart = new Dictionary<string, HealthDamageSummary>();
		foreach (object item in enumerable)
		{
			object damage = GetDictionaryValue(item);
			if (damage == null)
			{
				continue;
			}
			object partObj = FirstNonNull(GetFieldOrProperty(damage, "Part"), GetFieldOrProperty(damage, "part"), GetFieldOrProperty(damage, "BodyPart"));
			string partName = SimplifyBodyPartName(FirstNonEmpty(GetDisplayName(partObj), Convert.ToString(GetFieldOrProperty(damage, "PartName"), CultureInfo.InvariantCulture)));
			if (string.IsNullOrEmpty(partName))
			{
				continue;
			}
			float integrity = ReadIntegrity(partObj);
			string damageName = NormalizeDamageName(FirstNonEmpty(GetDisplayName(damage), GetDisplayName(GetFieldOrProperty(damage, "def"))));
			if (string.IsNullOrEmpty(damageName))
			{
				continue;
			}
			bool hasIntegrityLoss = integrity < 0.999f;
			int priority = DamagePriority(damageName);
			if (!hasIntegrityLoss)
			{
				priority = Math.Max(priority, 1);
			}
			if (byPart.TryGetValue(partName, out var current))
			{
				if (integrity < current.Integrity || (Math.Abs(integrity - current.Integrity) < 0.0001f && priority > current.Priority))
				{
					current.Integrity = integrity;
					current.HasIntegrityLoss = current.HasIntegrityLoss || hasIntegrityLoss;
				}
				if (priority > current.Priority)
				{
					current.Damage = damageName;
					current.Priority = priority;
				}
				current.HasIntegrityLoss = current.HasIntegrityLoss || hasIntegrityLoss;
			}
			else
			{
				byPart[partName] = new HealthDamageSummary
				{
					Part = partName,
					Integrity = integrity,
					Damage = damageName,
					Priority = priority,
					HasIntegrityLoss = hasIntegrityLoss
				};
			}
		}
		List<HealthDamageSummary> selected = new List<HealthDamageSummary>(byPart.Values);
		selected.Sort(delegate(HealthDamageSummary a, HealthDamageSummary b)
		{
			int compare = a.Integrity.CompareTo(b.Integrity);
			if (compare != 0)
			{
				return compare;
			}
			return b.Priority.CompareTo(a.Priority);
		});
		if (selected.Count > 3)
		{
			selected = selected.GetRange(0, 3);
		}
		if (selected.Count == 0)
		{
			return "";
		}
		string partPhrase = BuildHealthPartPhrase(selected);
		string damagePhrase = BuildDamagePhrase(selected);
		if (string.IsNullOrEmpty(partPhrase) && !string.IsNullOrEmpty(damagePhrase))
		{
			return damagePhrase;
		}
		if (string.IsNullOrEmpty(damagePhrase))
		{
			return partPhrase;
		}
		return partPhrase + "；" + damagePhrase;
	}

	private static float ReadIntegrity(object partObj)
	{
		string text = FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(partObj, "Integrity"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(partObj, "integrity"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(partObj, "HealthValue"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(partObj, "HP"), CultureInfo.InvariantCulture));
		if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			return Math.Max(0f, Math.Min(1f, result));
		}
		return 1f;
	}

	private static string BuildHealthPartPhrase(List<HealthDamageSummary> selected)
	{
		Dictionary<string, List<string>> groups = new Dictionary<string, List<string>>();
		foreach (HealthDamageSummary item in selected)
		{
			if (!item.HasIntegrityLoss)
			{
				continue;
			}
			string severity = IntegritySeverityText(item.Integrity);
			if (string.IsNullOrEmpty(severity))
			{
				continue;
			}
			if (!groups.TryGetValue(severity, out var parts))
			{
				parts = new List<string>();
				groups[severity] = parts;
			}
			parts.Add(item.Part);
		}
		List<string> phrases = new List<string>();
		foreach (string severity in new string[] { "已损毁", "几乎毁损", "严重损伤", "重伤", "中度受伤", "轻伤" })
		{
			if (groups.TryGetValue(severity, out var parts) && parts.Count > 0)
			{
				phrases.Add(JoinChineseList(parts) + severity);
			}
		}
		return string.Join("，", phrases.ToArray());
	}

	private static string BuildDamagePhrase(List<HealthDamageSummary> selected)
	{
		List<string> list = new List<string>();
		foreach (HealthDamageSummary item in selected)
		{
			string text = DamageTextForPrompt(item);
			if (!string.IsNullOrEmpty(text) && !list.Contains(text))
			{
				list.Add(text);
			}
		}
		return JoinChineseList(list);
	}

	private static string IntegritySeverityText(float integrity)
	{
		if (integrity <= 0f)
		{
			return "已损毁";
		}
		if (integrity <= 0.05f)
		{
			return "几乎毁损";
		}
		if (integrity <= 0.25f)
		{
			return "严重损伤";
		}
		if (integrity <= 0.5f)
		{
			return "重伤";
		}
		if (integrity <= 0.75f)
		{
			return "中度受伤";
		}
		if (integrity < 1f)
		{
			return "轻伤";
		}
		return "";
	}

	private static string SimplifyBodyPartName(string name)
	{
		string text = StripRichText(name ?? "").Trim();
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		text = text.Replace("肌肉", "");
		if (text.EndsWith("骨", StringComparison.Ordinal) && text.Length > 2)
		{
			return text;
		}
		return text;
	}

	private static string NormalizeDamageName(string name)
	{
		return StripRichText(name ?? "").Trim();
	}

	private static int DamagePriority(string damage)
	{
		if (string.IsNullOrEmpty(damage))
		{
			return 0;
		}
		if (damage.IndexOf("粉碎", StringComparison.Ordinal) >= 0)
		{
			return 6;
		}
		if (damage.IndexOf("撕碎", StringComparison.Ordinal) >= 0)
		{
			return 5;
		}
		if (damage.IndexOf("重", StringComparison.Ordinal) >= 0)
		{
			return 4;
		}
		if (damage.IndexOf("中", StringComparison.Ordinal) >= 0)
		{
			return 3;
		}
		if (damage.IndexOf("轻", StringComparison.Ordinal) >= 0)
		{
			return 2;
		}
		if (damage.IndexOf("伤", StringComparison.Ordinal) >= 0 || damage.IndexOf("割裂", StringComparison.Ordinal) >= 0)
		{
			return 1;
		}
		return 0;
	}

	private static string DamageTextForPrompt(HealthDamageSummary item)
	{
		if (item == null)
		{
			return "";
		}
		string damage = item.Damage;
		if (string.IsNullOrEmpty(damage))
		{
			return "";
		}
		if (!item.HasIntegrityLoss)
		{
			return NonIntegrityDamageTextForPrompt(item.Part, damage);
		}
		if (damage.IndexOf("粉碎", StringComparison.Ordinal) >= 0)
		{
			return "粉碎";
		}
		if (damage.IndexOf("撕碎", StringComparison.Ordinal) >= 0)
		{
			return "撕碎";
		}
		if (damage.IndexOf("割裂", StringComparison.Ordinal) >= 0 && damage.IndexOf("重", StringComparison.Ordinal) >= 0)
		{
			return "重度割裂";
		}
		if (damage.IndexOf("割裂", StringComparison.Ordinal) >= 0 && damage.IndexOf("中", StringComparison.Ordinal) >= 0)
		{
			return "中度割裂";
		}
		if (damage.IndexOf("割裂", StringComparison.Ordinal) >= 0 && damage.IndexOf("轻", StringComparison.Ordinal) >= 0)
		{
			return "轻度割裂";
		}
		return damage;
	}

	private static string NonIntegrityDamageTextForPrompt(string part, string damage)
	{
		part = StripRichText(part ?? "").Trim();
		damage = StripRichText(damage ?? "").Trim();
		if (string.IsNullOrEmpty(damage))
		{
			return "";
		}
		if (damage.IndexOf("精血", StringComparison.Ordinal) >= 0)
		{
			if (string.IsNullOrEmpty(part) || part == "全身")
			{
				return "全身精血受损";
			}
			return part + "精血受损";
		}
		if (damage.IndexOf("经脉", StringComparison.Ordinal) >= 0 || damage.IndexOf("脉", StringComparison.Ordinal) >= 0)
		{
			if (string.IsNullOrEmpty(part) || part == "全身")
			{
				return damage.IndexOf("堵", StringComparison.Ordinal) >= 0 || damage.IndexOf("阻", StringComparison.Ordinal) >= 0 ? "经脉阻滞不畅" : "经脉状态异常";
			}
			return part + (damage.IndexOf("堵", StringComparison.Ordinal) >= 0 || damage.IndexOf("阻", StringComparison.Ordinal) >= 0 ? "经脉阻滞不畅" : "经脉状态异常");
		}
		if (damage.IndexOf("中毒", StringComparison.Ordinal) >= 0 || damage.IndexOf("毒", StringComparison.Ordinal) >= 0)
		{
			return string.IsNullOrEmpty(part) || part == "全身" ? "中毒" : part + "受毒性影响";
		}
		if (damage.IndexOf("病", StringComparison.Ordinal) >= 0)
		{
			return string.IsNullOrEmpty(part) || part == "全身" ? "身体患病" : part + "患病";
		}
		if (damage.IndexOf("虚弱", StringComparison.Ordinal) >= 0 || damage.IndexOf("衰弱", StringComparison.Ordinal) >= 0)
		{
			return string.IsNullOrEmpty(part) || part == "全身" ? "身体虚弱" : part + "虚弱";
		}
		if (string.IsNullOrEmpty(part) || part == "全身")
		{
			return damage;
		}
		return part + damage;
	}

	private static string JoinChineseList(List<string> items)
	{
		if (items == null || items.Count == 0)
		{
			return "";
		}
		if (items.Count == 1)
		{
			return items[0];
		}
		if (items.Count == 2)
		{
			return items[0] + "和" + items[1];
		}
		return string.Join("、", items.GetRange(0, items.Count - 1).ToArray()) + "和" + items[items.Count - 1];
	}

	private static string SummarizeRecentGameMemories(string memories)
	{
		if (string.IsNullOrEmpty(memories) || memories == "none")
		{
			return "";
		}
		return TrimToLength(memories, 360);
	}

	private static bool IsStrictPlayerSectMember(object npc)
	{
		if (npc == null)
		{
			return false;
		}
		object fightBody = GetFieldOrProperty(npc, "FightBody");
		string camp = NormalizeInlineText(FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(npc, "Camp"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(fightBody, "Camp"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(fightBody, "m_Camp"), CultureInfo.InvariantCulture)));
		return IsPlayerCampText(camp);
	}

	private static bool IsPlayerCampText(string camp)
	{
		if (string.IsNullOrEmpty(camp) || IsUnhelpfulRawValue(camp))
		{
			return false;
		}
		return SameText(camp, "Player") || SameText(camp, "Self") || SameText(camp, "Home") || SameText(camp, "Own") || SameText(camp, "Camp1") || camp.EndsWith(".Player", StringComparison.OrdinalIgnoreCase);
	}

	private static bool IsFriendlyExternalCampText(string camp)
	{
		if (string.IsNullOrEmpty(camp) || IsUnhelpfulRawValue(camp))
		{
			return false;
		}
		return SameText(camp, "Friend") || SameText(camp, "Ally") || SameText(camp, "Friendly") || camp.EndsWith(".Friend", StringComparison.OrdinalIgnoreCase);
	}

	private static bool IsEnemyCampText(string camp)
	{
		if (string.IsNullOrEmpty(camp) || IsUnhelpfulRawValue(camp))
		{
			return false;
		}
		return SameText(camp, "Enemy") || SameText(camp, "Hostile") || camp.EndsWith(".Enemy", StringComparison.OrdinalIgnoreCase) || camp.EndsWith(".Hostile", StringComparison.OrdinalIgnoreCase);
	}

	private static bool IsAttackerEnemyTypeText(string enemyType)
	{
		if (string.IsNullOrEmpty(enemyType) || IsUnhelpfulRawValue(enemyType))
		{
			return false;
		}
		return ContainsAnyIgnoreCase(enemyType, "Attacker", "PlayerAttacker") && !ContainsAnyIgnoreCase(enemyType, "Defender");
	}

	private static NpcReferenceStatus CollectNpcReferenceStatus(object npc, object counterpart)
	{
		return CollectNpcReferenceStatus(npc, counterpart, null);
	}

	private static NpcReferenceStatus CollectNpcReferenceStatus(object npc, object counterpart, ReadableEventContext knownContext)
	{
		if (npc == null)
		{
			return new NpcReferenceStatus();
		}
		int cacheKey = GetNpcKey(npc);
		if (cacheKey <= 0)
		{
			cacheKey = RuntimeHelpers.GetHashCode(npc);
		}
		CachedNpcReferenceStatus cached;
		float now = Time.realtimeSinceStartup;
		if (cacheKey > 0 && NpcReferenceStatusCache.TryGetValue(cacheKey, out cached) && cached != null && cached.Status != null && cached.UntilRealtime > now)
		{
			return cached.Status;
		}
		NpcReferenceStatus status = CollectNpcReferenceStatusUncached(npc, knownContext);
		if (cacheKey > 0)
		{
			NpcReferenceStatusCache[cacheKey] = new CachedNpcReferenceStatus
			{
				Status = status,
				UntilRealtime = now + 10f
			};
		}
		return status;
	}

	private static NpcReferenceStatus CollectNpcPairStatus(object npc)
	{
		if (npc == null)
		{
			return new NpcReferenceStatus();
		}
		int cacheKey = GetNpcKey(npc);
		if (cacheKey <= 0)
		{
			cacheKey = RuntimeHelpers.GetHashCode(npc);
		}
		CachedNpcReferenceStatus cached;
		float now = Time.realtimeSinceStartup;
		if (cacheKey > 0 && NpcPairStatusCache.TryGetValue(cacheKey, out cached) && cached != null && cached.Status != null && cached.UntilRealtime > now)
		{
			return cached.Status;
		}
		NpcReferenceStatus status = CollectNpcPairStatusUncached(npc);
		if (cacheKey > 0)
		{
			NpcPairStatusCache[cacheKey] = new CachedNpcReferenceStatus
			{
				Status = status,
				UntilRealtime = now + 10f
			};
		}
		return status;
	}

	private static NpcReferenceStatus CollectNpcPairStatusUncached(object npc)
	{
		NpcReferenceStatus status = new NpcReferenceStatus();
		object fightBody = GetFieldOrProperty(npc, "FightBody");
		string camp = NormalizeInlineText(FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(npc, "Camp"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(fightBody, "Camp"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(fightBody, "m_Camp"), CultureInfo.InvariantCulture)));
		string enemyType = NormalizeInlineText(FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(npc, "EnemyType"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(fightBody, "EnemyType"), CultureInfo.InvariantCulture)));
		status.IsPlayerSectMember = IsStrictPlayerSectMember(npc);
		status.IsJoiner = ContainsAnyIgnoreCase(enemyType, "Joiner");
		bool enemyCamp = IsEnemyCampText(camp);
		bool attackerEnemyType = IsAttackerEnemyTypeText(enemyType);
		status.IsAttacker = !status.IsPlayerSectMember && !status.IsJoiner && (enemyCamp || attackerEnemyType);
		if (status.IsPlayerSectMember && !status.IsJoiner)
		{
			status.Role = NpcWorldRole.PlayerSectMember;
		}
		else if (status.IsJoiner)
		{
			status.Role = NpcWorldRole.Joiner;
		}
		else if (status.IsAttacker)
		{
			status.Role = NpcWorldRole.Attacker;
		}
		else
		{
			status.IsFriendlyExternal = !status.IsPlayerSectMember && IsFriendlyExternalCampText(camp);
			status.Role = status.IsFriendlyExternal ? NpcWorldRole.FriendlyExternal : NpcWorldRole.NeutralExternal;
		}
		return status;
	}

	private static NpcReferenceStatus CollectNpcReferenceStatusUncached(object npc, ReadableEventContext knownContext)
	{
		NpcReferenceStatus status = new NpcReferenceStatus();
		object fightBody = GetFieldOrProperty(npc, "FightBody");
		string camp = NormalizeInlineText(FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(npc, "Camp"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(fightBody, "Camp"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(fightBody, "m_Camp"), CultureInfo.InvariantCulture)));
		string enemyType = NormalizeInlineText(FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(npc, "EnemyType"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(fightBody, "EnemyType"), CultureInfo.InvariantCulture)));
		ReadableEventContext context = knownContext ?? BuildReadableEventContext(npc);
		string stateText = NormalizeInlineText((context == null ? "" : context.Summary) + " " + (context == null ? "" : context.WorkText));
		status.IsPlayerSectMember = IsStrictPlayerSectMember(npc);
		status.IsJoiner = ContainsAnyIgnoreCase(enemyType, "Joiner") || ContainsAnyIgnoreCase(stateText, "慕名而来", "申请加入");
		if (!status.IsPlayerSectMember)
		{
			status.SchoolRelation = CollectSchoolRelationContext(npc);
		}
		bool enemyCamp = IsEnemyCampText(camp);
		bool attackerEnemyType = IsAttackerEnemyTypeText(enemyType);
		bool combatState = ContainsAnyIgnoreCase(stateText, "攻击", "战斗", "袭击", "迎敌");
		status.IsAttacker = !status.IsPlayerSectMember && !status.IsJoiner && (enemyCamp || attackerEnemyType);
		status.IsFriendlyExternal = !status.IsPlayerSectMember && !status.IsAttacker && (IsFriendlyExternalCampText(camp) || (status.SchoolRelation != null && (status.SchoolRelation.IsSubmittedToPlayer || status.SchoolRelation.IsFriendlyToPlayer)));
		object target = FirstNonNull(
			GetFieldOrProperty(fightBody, "_Target"),
			GetFieldOrProperty(fightBody, "Target"),
			GetFieldOrProperty(fightBody, "target"),
			GetFieldOrProperty(fightBody, "FightTarget"),
			GetFieldOrProperty(fightBody, "AttackTarget"),
			GetFieldOrProperty(npc, "Target"),
			GetFieldOrProperty(npc, "target"));
		if (target != null)
		{
			object resolvedTarget = ResolveFightTargetThing(target);
			string targetName = FirstNonEmpty(GetDisplayName(resolvedTarget), GetDisplayName(target));
			if (!string.IsNullOrEmpty(targetName))
			{
				status.TargetName = targetName;
			}
			if (IsNpcLikeObject(resolvedTarget) && !status.IsPlayerSectMember && !status.IsJoiner && !status.IsFriendlyExternal && (enemyCamp || attackerEnemyType || combatState))
			{
				status.IsAttacker = true;
			}
		}
		if (status.IsPlayerSectMember)
		{
			status.IsAttacker = false;
		}
		string faction = CollectNpcFactionName(npc);
		status.AttackReason = "";
		if (status.IsPlayerSectMember && !status.IsJoiner)
		{
			status.Role = NpcWorldRole.PlayerSectMember;
			status.RoleLabel = "玩家门派成员";
			status.Affiliation = "玩家门派成员";
			status.ReferenceRelation = "本门成员";
		}
		else if (status.IsJoiner)
		{
			status.Role = NpcWorldRole.Joiner;
			status.RoleLabel = "请求加入者";
			status.Affiliation = "请求加入者";
			status.ReferenceRelation = "正在申请加入玩家门派";
			status.Intent = "慕名而来，想加入玩家门派";
		}
		else if (status.SchoolRelation != null && status.SchoolRelation.IsSubmittedToPlayer)
		{
			status.Role = NpcWorldRole.SubmittedExternal;
			status.RoleLabel = "臣服外部门派人物";
			status.Affiliation = string.IsNullOrEmpty(faction) ? "外部门派成员" : ("外部门派成员：" + faction);
			status.ReferenceRelation = "不属于玩家门派；所属门派已臣服玩家门派";
			status.Intent = "作为臣服外部门派成员留在当前地图";
		}
		else if (status.IsFriendlyExternal)
		{
			status.Role = NpcWorldRole.FriendlyExternal;
			status.RoleLabel = "外部友方人物";
			status.Affiliation = string.IsNullOrEmpty(faction) ? "外部门派友方人物" : faction;
			status.ReferenceRelation = "对玩家门派友好";
		}
		else if (status.IsAttacker)
		{
			status.Role = NpcWorldRole.Attacker;
			status.RoleLabel = "袭击者";
			status.Affiliation = string.IsNullOrEmpty(faction) ? "外来来袭者" : ("外来来袭者，可能来自" + faction);
			status.ReferenceRelation = "与玩家门派敌对";
			status.Intent = "正在进攻玩家门派";
		}
		else if (!string.IsNullOrEmpty(faction))
		{
			status.Role = (status.SchoolRelation != null && status.SchoolRelation.IsHostileToPlayer) ? NpcWorldRole.HostileExternal : NpcWorldRole.NeutralExternal;
			status.RoleLabel = status.Role == NpcWorldRole.HostileExternal ? "外部关系紧张人物" : "普通外部人物";
			status.Affiliation = faction;
			status.ReferenceRelation = status.Role == NpcWorldRole.HostileExternal ? "所属门派与玩家门派关系紧张" : "外部人物";
		}
		else if (!string.IsNullOrEmpty(camp) && !IsUnhelpfulRawValue(camp))
		{
			status.Role = NpcWorldRole.NeutralExternal;
			status.RoleLabel = "外部或临时人物";
			status.Affiliation = "外部或临时人物";
			status.ReferenceRelation = "与玩家门派关系不明";
		}
		else
		{
			status.Role = NpcWorldRole.Unknown;
			status.RoleLabel = "关系不明人物";
		}
		return status;
	}

	private static string CollectAttackReason(object npc)
	{
		List<string> parts = new List<string>();
		AddAttackReasonPart(parts, ReadEventDescriptionFromNpc(npc));
		AddAttackReasonPart(parts, ReadStoryLikeDescription(npc));
		object fightBody = GetFieldOrProperty(npc, "FightBody");
		AddAttackReasonPart(parts, ReadStoryLikeDescription(fightBody));
		string result = string.Join("；", parts.ToArray());
		return TrimToLength(result, 120);
	}

	private static void AddAttackReasonPart(List<string> parts, string text)
	{
		text = NormalizeInlineText(StripRichText(text));
		if (string.IsNullOrEmpty(text) || IsUnhelpfulRawValue(text))
		{
			return;
		}
		if (parts != null && !parts.Contains(text))
		{
			parts.Add(text);
		}
	}

	private static string ReadEventDescriptionFromNpc(object npc)
	{
		if (npc == null)
		{
			return "";
		}
		int eventId;
		if (!TryConvertInt(FirstNonNull(
			GetFieldOrProperty(npc, "StoryCMD"),
			GetFieldOrProperty(npc, "storyCMD"),
			GetFieldOrProperty(npc, "StoryId"),
			GetFieldOrProperty(npc, "StoryID"),
			GetFieldOrProperty(npc, "EventId"),
			GetFieldOrProperty(npc, "EventID")), out eventId) || eventId <= 0)
		{
			return "";
		}
		object eventMgr = FirstNonNull(
			GetFieldOrProperty(TypeByName("XiaWorld.GameEventMgr"), "Instance"),
			GetFieldOrProperty(TypeByName("GameEventMgr"), "Instance"),
			GetFieldOrProperty(GetWorldInstance(), "GameEventMgr"),
			GetFieldOrProperty(GetWorldInstance(), "gameEventMgr"));
		object data = FirstNonNull(
			Invoke(eventMgr, "GetEventData", eventId),
			Invoke(TypeByName("XiaWorld.GameEventMgr"), "GetEventData", eventId),
			Invoke(TypeByName("GameEventMgr"), "GetEventData", eventId));
		return NormalizeInlineText(FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(data, "Desc"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(data, "DisplayName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(data, "Name"), CultureInfo.InvariantCulture)));
	}

	private static string ReadStoryLikeDescription(object obj)
	{
		if (obj == null)
		{
			return "";
		}
		string raw = FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(obj, "TalkStory"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(obj, "talkStory"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(obj, "StoryName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(obj, "Story"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(obj, "StoryDef"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(obj, "StoryDesc"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(obj, "Reason"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(obj, "AttackReason"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(obj, "EventName"), CultureInfo.InvariantCulture));
		raw = NormalizeInlineText(raw);
		if (string.IsNullOrEmpty(raw) || IsUnhelpfulRawValue(raw))
		{
			return "";
		}
		return HumanizeStoryKey(raw);
	}

	private static string HumanizeStoryKey(string raw)
	{
		raw = NormalizeInlineText(raw);
		if (string.IsNullOrEmpty(raw))
		{
			return "";
		}
		if (ContainsAnyIgnoreCase(raw, "FightMap_NormalTalk"))
		{
			return "战斗地图中的普通敌对状态";
		}
		if (ContainsAnyIgnoreCase(raw, "Rob", "抢", "劫"))
		{
			return "可能与抢夺或打劫事件有关";
		}
		if (ContainsAnyIgnoreCase(raw, "Enemy", "Attack", "Fight", "袭击", "进攻"))
		{
			return "敌对或袭击事件";
		}
		return raw;
	}

	private static SchoolRelationContext CollectSchoolRelationContext(object npc)
	{
		SchoolRelationContext context = new SchoolRelationContext();
		if (!TryGetNpcSchoolId(npc, out context.SchoolId))
		{
			context.DebugText = "schoolId=";
			return context;
		}
		context.HasSchoolId = true;
		object world = GetWorldInstance();
		object schoolMgr = FirstNonNull(
			GetFieldOrProperty(TypeByName("XiaWorld.SchoolMgr"), "Instance"),
			GetFieldOrProperty(TypeByName("SchoolMgr"), "Instance"),
			GetFieldOrProperty(world, "SchoolMgr"),
			GetFieldOrProperty(world, "schoolMgr"));
		object schoolGlobalMgr = FirstNonNull(
			GetFieldOrProperty(TypeByName("XiaWorld.SchoolGlobleMgr"), "Instance"),
			GetFieldOrProperty(TypeByName("SchoolGlobleMgr"), "Instance"),
			GetFieldOrProperty(world, "SchoolGlobleMgr"),
			GetFieldOrProperty(world, "schoolGlobleMgr"));
		if (TryConvertInt(FirstNonNull(
			Invoke(schoolMgr, "GetSchoolRelation", context.SchoolId),
			Invoke(world, "GetSchoolRelation", context.SchoolId),
			Invoke(TypeByName("SchoolMgr"), "GetSchoolRelation", context.SchoolId)), out var relation))
		{
			context.RelationKnown = true;
			context.Relation = relation;
			context.IsFriendlyToPlayer = relation >= 600;
			context.IsHostileToPlayer = relation <= -400;
		}
		bool submitted;
		if (TryConvertBool(FirstNonNull(
			Invoke(world, "IsSchoolSubmissionToPlayer", context.SchoolId),
			Invoke(schoolMgr, "IsSchoolSubmissionToPlayer", context.SchoolId),
			Invoke(schoolGlobalMgr, "IsSchoolSubmissionToPlayer", context.SchoolId)), out submitted) && submitted)
		{
			context.IsSubmittedToPlayer = true;
		}
		object power = FirstNonNull(Invoke(schoolGlobalMgr, "GetSchoolPower", context.SchoolId), Invoke(TypeByName("XiaWorld.SchoolGlobleMgr"), "GetSchoolPower", context.SchoolId));
		if (power != null)
		{
			context.PowerSubmissionDay = NormalizeInlineText(Convert.ToString(GetFieldOrProperty(power, "SubmissionDay"), CultureInfo.InvariantCulture));
			context.PowerSuzerain = NormalizeInlineText(Convert.ToString(GetFieldOrProperty(power, "Suzerain"), CultureInfo.InvariantCulture));
			context.PowerState = NormalizeInlineText(Convert.ToString(GetFieldOrProperty(power, "State"), CultureInfo.InvariantCulture));
			if (IsTruthyText(context.PowerSuzerain) || IsPositiveNumberText(context.PowerSubmissionDay))
			{
				context.IsSubmittedToPlayer = true;
			}
		}
		context.DebugText = "schoolId=" + context.SchoolId.ToString(CultureInfo.InvariantCulture)
			+ ",relation=" + (context.RelationKnown ? context.Relation.ToString(CultureInfo.InvariantCulture) : "")
			+ ",submitted=" + context.IsSubmittedToPlayer
			+ ",suzerain=" + SafeLine(context.PowerSuzerain)
			+ ",submissionDay=" + SafeLine(context.PowerSubmissionDay)
			+ ",state=" + SafeLine(context.PowerState);
		return context;
	}

	private static bool TryGetNpcSchoolId(object npc, out int schoolId)
	{
		schoolId = 0;
		if (npc == null)
		{
			return false;
		}
		object propertyMgr = GetFieldOrProperty(npc, "PropertyMgr");
		object school = FirstNonNull(GetFieldOrProperty(npc, "School"), GetFieldOrProperty(npc, "school"), GetFieldOrProperty(propertyMgr, "School"), GetFieldOrProperty(propertyMgr, "school"));
		return TryConvertInt(FirstNonNull(
			GetFieldOrProperty(npc, "SchoolID"),
			GetFieldOrProperty(npc, "schoolID"),
			GetFieldOrProperty(npc, "SchoolId"),
			GetFieldOrProperty(npc, "schoolId"),
			GetFieldOrProperty(propertyMgr, "SchoolID"),
			GetFieldOrProperty(propertyMgr, "schoolID"),
			GetFieldOrProperty(propertyMgr, "SchoolId"),
			GetFieldOrProperty(propertyMgr, "schoolId"),
			GetFieldOrProperty(school, "ID"),
			GetFieldOrProperty(school, "Id"),
			GetFieldOrProperty(school, "id")), out schoolId) && schoolId > 0;
	}

	private static bool IsTruthyText(string text)
	{
		if (string.IsNullOrEmpty(text) || IsUnhelpfulRawValue(text))
		{
			return false;
		}
		return SameText(text, "True") || SameText(text, "Yes") || text == "1";
	}

	private static bool IsPositiveNumberText(string text)
	{
		if (string.IsNullOrEmpty(text) || IsUnhelpfulRawValue(text))
		{
			return false;
		}
		double value;
		return double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value) && value > 0.0;
	}

	private static void AppendReferenceDirectionLine(StringBuilder builder, NpcReferenceStatus status, string name)
	{
		if (builder == null || status == null)
		{
			return;
		}
		List<string> parts = new List<string>();
		if (!string.IsNullOrEmpty(status.Intent))
		{
			parts.Add(status.Intent);
		}
		else if (!string.IsNullOrEmpty(status.ReferenceRelation) && !SameText(status.ReferenceRelation, "本门成员"))
		{
			parts.Add(status.ReferenceRelation);
		}
		if (!string.IsNullOrEmpty(status.TargetName))
		{
			parts.Add("当前目标是" + status.TargetName);
		}
		if (parts.Count > 0)
		{
			builder.AppendLine(name + "：" + string.Join("；", parts.ToArray()) + "。");
		}
	}

	private static void AppendMonologueReferenceDirection(StringBuilder builder, NpcReferenceStatus status, string name)
	{
		if (builder == null || status == null || string.IsNullOrEmpty(name))
		{
			return;
		}
		switch (status.Role)
		{
		case NpcWorldRole.PlayerSectMember:
		case NpcWorldRole.FriendlyExternal:
		case NpcWorldRole.NeutralExternal:
		case NpcWorldRole.Unknown:
			AppendTargetOnlyDirection(builder, status, name);
			return;
		case NpcWorldRole.SubmittedExternal:
			AppendTargetOnlyDirection(builder, status, name);
			return;
		case NpcWorldRole.Joiner:
			builder.AppendLine(name + "正在等待加入玩家门派，尚未成为玩家门派成员。");
			AppendTargetOnlyDirection(builder, status, name);
			return;
		case NpcWorldRole.Attacker:
			builder.AppendLine(name + "正在进攻玩家门派。");
			AppendTargetOnlyDirection(builder, status, name);
			return;
		case NpcWorldRole.HostileExternal:
			builder.AppendLine(name + "所属势力与玩家门派关系紧张；除非当前事件需要，不要反复提门派关系。");
			AppendTargetOnlyDirection(builder, status, name);
			return;
		}
	}

	private static void AppendTargetOnlyDirection(StringBuilder builder, NpcReferenceStatus status, string name)
	{
		if (builder == null || status == null || string.IsNullOrEmpty(status.TargetName))
		{
			return;
		}
		builder.AppendLine(name + "当前目标是" + status.TargetName + "。");
	}

	private static void AppendDialogueReferenceDirection(StringBuilder builder, string nameA, NpcReferenceStatus statusA, string nameB, NpcReferenceStatus statusB)
	{
		if (builder == null || statusA == null || statusB == null)
		{
			return;
		}
		if (statusA.Role == statusB.Role)
		{
			AppendSameRoleDialogueDirection(builder, nameA, statusA, nameB, statusB);
			return;
		}
		List<string> parts = new List<string>();
		string lineA = BuildCompactDialogueRoleLine(nameA, statusA);
		string lineB = BuildCompactDialogueRoleLine(nameB, statusB);
		if (!string.IsNullOrEmpty(lineA))
		{
			parts.Add(lineA);
		}
		if (!string.IsNullOrEmpty(lineB))
		{
			parts.Add(lineB);
		}
		if (parts.Count > 0)
		{
			builder.AppendLine(string.Join("；", parts.ToArray()) + "。");
		}
		if ((statusA.IsAttacker && IsPlayerRelatedForDialoguePrompt(statusB)) || (statusB.IsAttacker && IsPlayerRelatedForDialoguePrompt(statusA)))
		{
			builder.AppendLine("双方立场不同，语气可以带警惕、质问、试探或战斗间隙的短促交流。");
			builder.AppendLine("不要让任何角色改变阵营，不要推进战斗结果。");
			return;
		}
		if (statusA.IsJoiner || statusB.IsJoiner)
		{
			builder.AppendLine("请求加入者尚未成为玩家门派成员，不要写成同门师兄弟。");
			return;
		}
		if (statusA.IsPlayerSectMember != statusB.IsPlayerSectMember || statusA.Role == NpcWorldRole.SubmittedExternal || statusB.Role == NpcWorldRole.SubmittedExternal || statusA.IsFriendlyExternal || statusB.IsFriendlyExternal)
		{
			builder.AppendLine("可自然交谈，但不要把外部人物、臣服外部门派人物或请求加入者写成玩家门派成员。");
		}
	}

	private static void AppendSameRoleDialogueDirection(StringBuilder builder, string nameA, NpcReferenceStatus statusA, string nameB, NpcReferenceStatus statusB)
	{
		switch (statusA.Role)
		{
		case NpcWorldRole.PlayerSectMember:
		case NpcWorldRole.SubmittedExternal:
		case NpcWorldRole.FriendlyExternal:
		case NpcWorldRole.NeutralExternal:
		case NpcWorldRole.Unknown:
			return;
		case NpcWorldRole.Joiner:
			builder.AppendLine(nameA + "和" + nameB + "都在等待加入玩家门派；可以写期待、忐忑、观察或互相打气，不要写成已经入门。");
			return;
		case NpcWorldRole.Attacker:
			builder.AppendLine(nameA + "和" + nameB + "正在进攻玩家门派。");
			builder.AppendLine("可以写战斗或行动间隙的提醒、试探、抱怨、退意或继续进攻的念头，不要推进战斗结果。");
			return;
		case NpcWorldRole.HostileExternal:
			builder.AppendLine(nameA + "和" + nameB + "所属势力都与玩家门派关系紧张；除非当前事件需要，不要反复提门派关系。");
			return;
		}
	}

	private static string BuildCompactDialogueRoleLine(string name, NpcReferenceStatus status)
	{
		if (status == null || string.IsNullOrEmpty(name))
		{
			return "";
		}
		if (status.IsPlayerSectMember)
		{
			return name + "是玩家门派成员";
		}
		if (status.IsAttacker)
		{
			return name + "正在进攻玩家门派";
		}
		if (status.IsJoiner)
		{
			return name + "正在申请加入玩家门派";
		}
		if (status.Role == NpcWorldRole.SubmittedExternal)
		{
			return name + "来自臣服于玩家门派的外部门派";
		}
		if (status.IsFriendlyExternal)
		{
			return name + "是外部友方人物";
		}
		if (status.Role == NpcWorldRole.HostileExternal)
		{
			return name + "所属势力与玩家门派关系紧张";
		}
		return "";
	}

	private static bool IsPlayerRelatedForDialoguePrompt(NpcReferenceStatus status)
	{
		return status != null && (status.IsPlayerSectMember || status.IsFriendlyExternal || status.Role == NpcWorldRole.SubmittedExternal);
	}

	private static string CollectNpcFactionName(object npc)
	{
		if (npc == null)
		{
			return "";
		}
		object propertyMgr = GetFieldOrProperty(npc, "PropertyMgr");
		object school = FirstNonNull(
			GetFieldOrProperty(npc, "School"),
			GetFieldOrProperty(npc, "school"),
			GetFieldOrProperty(npc, "Sect"),
			GetFieldOrProperty(npc, "sect"),
			GetFieldOrProperty(npc, "Faction"),
			GetFieldOrProperty(npc, "faction"),
			GetFieldOrProperty(npc, "CampDef"),
			GetFieldOrProperty(npc, "campDef"),
			GetFieldOrProperty(propertyMgr, "School"),
			GetFieldOrProperty(propertyMgr, "Sect"),
			GetFieldOrProperty(propertyMgr, "Faction"));
		string name = FirstNonEmpty(
			GetDisplayName(school),
			Convert.ToString(GetFieldOrProperty(npc, "SchoolName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(npc, "SectName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(npc, "FactionName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(npc, "CampName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(propertyMgr, "SchoolName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(propertyMgr, "SectName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(propertyMgr, "FactionName"), CultureInfo.InvariantCulture));
		name = NormalizeInlineText(name);
		return IsUnhelpfulRawValue(name) ? "" : name;
	}

	private static string ProbeValue(params object[] values)
	{
		if (values == null)
		{
			return "";
		}
		foreach (object value in values)
		{
			string text = NormalizeInlineText(Convert.ToString(value, CultureInfo.InvariantCulture));
			if (!string.IsNullOrEmpty(text) && !IsUnhelpfulRawValue(text))
			{
				return text;
			}
		}
		return "";
	}

	private static bool ContainsAnyIgnoreCase(string text, params string[] values)
	{
		if (string.IsNullOrEmpty(text) || values == null)
		{
			return false;
		}
		for (int i = 0; i < values.Length; i++)
		{
			if (ContainsIgnoreCase(text, values[i]))
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsUnhelpfulRawValue(string value)
	{
		string text = (value ?? "").Trim();
		return string.IsNullOrEmpty(text) || text == "0" || SameText(text, "None") || SameText(text, "null");
	}

	private static string CollectRelationshipSummary(object a, object b)
	{
		if (a == null || b == null)
		{
			return "";
		}
		string npcName = GetNpcName(a);
		string npcName2 = GetNpcName(b);
		string cacheKey = RelationshipCacheKey(a, b);
		CachedRelationshipSummary cached;
		float now = Time.realtimeSinceStartup;
		if (!string.IsNullOrEmpty(cacheKey) && RelationshipSummaryCache.TryGetValue(cacheKey, out cached) && cached != null && cached.UntilRealtime > now)
		{
			return cached.Summary ?? "";
		}
		string summary = CollectRelationshipTitleSummary(a, b, npcName, npcName2);
		if (!string.IsNullOrEmpty(cacheKey))
		{
			RelationshipSummaryCache[cacheKey] = new CachedRelationshipSummary
			{
				Summary = summary,
				UntilRealtime = now + 10f
			};
		}
		return summary;
	}

	private static string RelationshipCacheKey(object a, object b)
	{
		int keyA = GetNpcKey(a);
		if (keyA <= 0 && a != null)
		{
			keyA = RuntimeHelpers.GetHashCode(a);
		}
		int keyB = GetNpcKey(b);
		if (keyB <= 0 && b != null)
		{
			keyB = RuntimeHelpers.GetHashCode(b);
		}
		if (keyA <= 0 || keyB <= 0)
		{
			return "";
		}
		return keyA <= keyB ? (keyA.ToString(CultureInfo.InvariantCulture) + "|" + keyB.ToString(CultureInfo.InvariantCulture)) : (keyB.ToString(CultureInfo.InvariantCulture) + "|" + keyA.ToString(CultureInfo.InvariantCulture));
	}

	private static string CollectRelationshipTitleSummary(object a, object b, string nameA, string nameB)
	{
		string relationAB = ReadRelationshipDescription(a, b, nameB);
		string relationBA = ReadRelationshipDescription(b, a, nameA);
		if (!string.IsNullOrEmpty(relationAB))
		{
			return NormalizeDialogueRelationshipLine(nameA, relationAB);
		}
		if (!string.IsNullOrEmpty(relationBA))
		{
			return NormalizeDialogueRelationshipLine(nameB, relationBA);
		}
		return "";
	}

	private static string ReadRelationshipDescription(object source, object target, string targetName)
	{
		object relationData = GetRelationData(source);
		if (relationData == null || target == null)
		{
			return "";
		}
		object relationships = Invoke(relationData, "GetRelationShip", target);
		if (!(relationships is IEnumerable enumerable) || relationships is string)
		{
			return ReadRelationshipDescriptionFromMaps(relationData, target, targetName, source);
		}
		List<string> names = new List<string>();
		foreach (object item in enumerable)
		{
			string relationId = GetRelationshipId(item);
			if (string.IsNullOrEmpty(relationId))
			{
				continue;
			}
			string displayName = ResolveRelationshipDisplayName(item, relationId, source, target);
			string desc = BuildRelationshipDescription(relationId, displayName, targetName);
			if (!string.IsNullOrEmpty(desc) && !names.Contains(desc))
			{
				names.Add(desc);
			}
		}
		if (names.Count == 0)
		{
			string mapped = ReadRelationshipDescriptionFromMaps(relationData, target, targetName, source);
			if (!string.IsNullOrEmpty(mapped))
			{
				names.Add(mapped);
			}
		}
		return string.Join("、", names.ToArray());
	}

	private static string ReadRelationshipDescriptionFromMaps(object relationData, object target, string targetName, object source)
	{
		object map = GetFieldOrProperty(relationData, "m_mapRelationShips");
		if (!(map is IEnumerable enumerable) || map is string)
		{
			return "";
		}
		List<string> names = new List<string>();
		foreach (object entry in enumerable)
		{
			string relationId = NormalizeRelationId(Convert.ToString(GetFieldOrProperty(entry, "Key"), CultureInfo.InvariantCulture));
			object value = GetDictionaryValue(entry);
			if (string.IsNullOrEmpty(relationId) || !NpcEnumerableContains(value, target))
			{
				continue;
			}
			string displayName = ResolveRelationshipDisplayName(null, relationId, source, target);
			string desc = BuildRelationshipDescription(relationId, displayName, targetName);
			if (!string.IsNullOrEmpty(desc) && !names.Contains(desc))
			{
				names.Add(desc);
			}
		}
		return string.Join("、", names.ToArray());
	}

	private static bool NpcEnumerableContains(object value, object target)
	{
		if (value == null || target == null)
		{
			return false;
		}
		if (object.ReferenceEquals(value, target))
		{
			return true;
		}
		if (!(value is IEnumerable enumerable) || value is string)
		{
			return RelationValueMatchesTarget(value, target, GetNpcKey(target), GetNpcRelationId(target));
		}
		int targetKey = GetNpcKey(target);
		int targetRelationId = GetNpcRelationId(target);
		foreach (object item in enumerable)
		{
			if (RelationValueMatchesTarget(item, target, targetKey, targetRelationId))
			{
				return true;
			}
		}
		return false;
	}

	private static string GetRelationshipId(object relation)
	{
		if (relation == null)
		{
			return "";
		}
		string text = FirstNonEmpty(
			GetDefinitionId(relation),
			Convert.ToString(GetFieldOrProperty(relation, "defName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(relation, "Defname"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(relation, "name"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(relation, "RelationName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(relation, "Relation"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(GetFieldOrProperty(relation, "def"), "Name"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(GetFieldOrProperty(relation, "Def"), "Name"), CultureInfo.InvariantCulture));
		text = NormalizeRelationId(text);
		if (!string.IsNullOrEmpty(text) && !LooksLikeTypeName(text))
		{
			return text;
		}
		text = NormalizeRelationId(Convert.ToString(relation, CultureInfo.InvariantCulture));
		return LooksLikeTypeName(text) ? "" : text;
	}

	private static bool LooksLikeTypeName(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		return text.IndexOf("XiaWorld.", StringComparison.Ordinal) >= 0 || text.IndexOf("System.", StringComparison.Ordinal) >= 0 || text.IndexOf("+", StringComparison.Ordinal) >= 0;
	}

	private static string BuildRelationshipDescription(string relationId, string displayName, string targetName)
	{
		if (string.IsNullOrEmpty(displayName))
		{
			return "";
		}
		return NormalizeInlineText(targetName + "是我的" + displayName);
	}

	private static string NormalizeDialogueRelationshipLine(string ownerName, string relationText)
	{
		string text = NormalizeInlineText(relationText);
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		string prefix = "是我的";
		int index = text.IndexOf(prefix, StringComparison.Ordinal);
		if (!string.IsNullOrEmpty(ownerName) && index >= 0)
		{
			text = text.Substring(0, index) + "是" + ownerName + "的" + text.Substring(index + prefix.Length);
		}
		return text.TrimEnd('。', '；', ';');
	}

	private static object GetRelationData(object npc)
	{
		object propertyMgr = GetFieldOrProperty(npc, "PropertyMgr");
		return FirstNonNull(GetFieldOrProperty(propertyMgr, "RelationData"), GetFieldOrProperty(npc, "RelationData"), GetFieldOrProperty(npc, "Relation"), GetFieldOrProperty(npc, "RelationMgr"));
	}

	private static string ResolveRelationshipDisplayName(object relation, string relationId, object source, object target)
	{
		if (string.IsNullOrEmpty(relationId))
		{
			return "";
		}
		string relationName = CleanRelationshipDisplayName(Convert.ToString(Invoke(relation, "GetRelationName", source, target), CultureInfo.InvariantCulture), relationId);
		if (!string.IsNullOrEmpty(relationName))
		{
			return relationName;
		}
		relationName = CleanRelationshipDisplayName(FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(relation, "DisplayName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(relation, "displayName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(relation, "RelationName"), CultureInfo.InvariantCulture)), relationId);
		if (!string.IsNullOrEmpty(relationName))
		{
			return relationName;
		}
		object def = ResolveRelationshipDef(relationId);
		string gameName = Convert.ToString(Invoke(def, "GetRelationName", source, target), CultureInfo.InvariantCulture);
		return CleanRelationshipDisplayName(gameName, relationId);
	}

	private static string CleanRelationshipDisplayName(string value, string relationId)
	{
		string text = FirstRelationDisplayName(value);
		if (string.IsNullOrEmpty(text) || SameText(text, relationId) || LooksLikeTypeName(text) || IsUnhelpfulRawValue(text))
		{
			return "";
		}
		return text;
	}

	private static object ResolveRelationshipDef(string relationId)
	{
		object defs = FirstNonNull(GetFieldOrProperty(TypeByName("XiaWorld.NpcRelationDefs"), "Instance"), GetFieldOrProperty(TypeByName("XiaWorld.NpcRelationDefs"), "inst"), GetFieldOrProperty(TypeByName("XiaWorld.NpcRelationDefs"), "self"));
		return FirstNonNull(Invoke(defs, "GetDef", relationId), Invoke(defs, "Get", relationId), Invoke(defs, "Find", relationId));
	}

	private static string NormalizeRelationId(string value)
	{
		value = NormalizeInlineText(value);
		if (string.IsNullOrEmpty(value) || value == "null" || value == "None")
		{
			return "";
		}
		return value;
	}

	private static string FirstRelationDisplayName(string value)
	{
		value = NormalizeInlineText(value);
		if (string.IsNullOrEmpty(value))
		{
			return "";
		}
		string[] parts = value.Split(new char[] { ',', '，', '、' }, StringSplitOptions.RemoveEmptyEntries);
		return parts.Length > 0 ? parts[0].Trim() : value;
	}

	private static string GetNpcSexText(object npc)
	{
		return FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(npc, "Sex"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(npc, "sex"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(GetFieldOrProperty(npc, "PropertyMgr"), "Sex"), CultureInfo.InvariantCulture));
	}

	private static bool RelationValueMatchesTarget(object value, object target, int targetKey, int targetRelationId)
	{
		if (value == null || target == null)
		{
			return false;
		}
		if (object.ReferenceEquals(value, target))
		{
			return true;
		}
		object[] candidates = new object[8]
		{
			GetFieldOrProperty(value, "Npc"),
			GetFieldOrProperty(value, "npc"),
			GetFieldOrProperty(value, "Target"),
			GetFieldOrProperty(value, "target"),
			GetFieldOrProperty(value, "Other"),
			GetFieldOrProperty(value, "other"),
			GetFieldOrProperty(value, "Thing"),
			GetFieldOrProperty(value, "thing")
		};
		foreach (object candidate in candidates)
		{
			if (candidate == null)
			{
				continue;
			}
			if (object.ReferenceEquals(candidate, target))
			{
				return true;
			}
			int candidateKey = GetNpcKey(candidate);
			if (targetKey != 0 && candidateKey == targetKey)
			{
				return true;
			}
			int candidateRelationId = GetNpcRelationId(candidate);
			if (targetRelationId != 0 && candidateRelationId == targetRelationId)
			{
				return true;
			}
		}
		if (targetKey != 0)
		{
			object id = FirstNonNull(GetFieldOrProperty(value, "NpcID"), GetFieldOrProperty(value, "npcID"), GetFieldOrProperty(value, "TargetID"), GetFieldOrProperty(value, "targetID"), GetFieldOrProperty(value, "Key"), GetFieldOrProperty(value, "key"));
			if (TryConvertInt(id, out var idInt) && idInt == targetKey)
			{
				return true;
			}
		}
		if (targetRelationId != 0)
		{
			object id2 = FirstNonNull(GetFieldOrProperty(value, "NpcID"), GetFieldOrProperty(value, "npcID"), GetFieldOrProperty(value, "TargetID"), GetFieldOrProperty(value, "targetID"), GetFieldOrProperty(value, "ID"), GetFieldOrProperty(value, "id"));
			if (TryConvertInt(id2, out var relationIdInt) && relationIdInt == targetRelationId)
			{
				return true;
			}
		}
		return false;
	}

	private static string SummarizeSituationContext(object npc)
	{
		ReadableEventContext readableEventContext = BuildReadableEventContext(npc);
		if (readableEventContext == null)
		{
			return "";
		}
		List<string> list = new List<string>();
		if (!string.IsNullOrEmpty(readableEventContext.Summary))
		{
			list.Add(readableEventContext.Summary);
		}
		else if (!string.IsNullOrEmpty(readableEventContext.ThingTargetName))
		{
			list.Add("相关事物:" + readableEventContext.ThingTargetName);
		}
		if (!string.IsNullOrEmpty(FirstNonEmpty(readableEventContext.LocationText, readableEventContext.PlaceText)))
		{
			list.Add("所在位置:" + FirstNonEmpty(readableEventContext.LocationText, readableEventContext.PlaceText) + "旁");
		}
		return string.Join("；", list.ToArray());
	}

	private static ReadableEventContext BuildReadableEventContext(object npc)
	{
		if (npc == null)
		{
			return null;
		}
		int cacheKey = GetNpcKey(npc);
		if (cacheKey <= 0)
		{
			cacheKey = RuntimeHelpers.GetHashCode(npc);
		}
		float now = Time.realtimeSinceStartup;
		CachedReadableEventContext cached;
		if (cacheKey > 0 && ReadableEventContextCache.TryGetValue(cacheKey, out cached) && cached != null && cached.UntilRealtime > now)
		{
			return cached.Context;
		}
		ReadableEventContext context = BuildReadableEventContextUncached(npc);
		if (cacheKey > 0)
		{
			ReadableEventContextCache[cacheKey] = new CachedReadableEventContext
			{
				Context = context,
				UntilRealtime = now + 3f
			};
		}
		return context;
	}

	private static ReadableEventContext BuildReadableEventContextUncached(object npc)
	{
		ReadableEventContext readableEventContext = new ReadableEventContext();
		string lifeStatus = CollectNpcLifeStatusForPrompt(npc);
		if (ContainsAnyIgnoreCase(lifeStatus, "昏迷", "弥留"))
		{
			readableEventContext.WorkText = lifeStatus;
			readableEventContext.Summary = lifeStatus;
			readableEventContext.EventText = lifeStatus;
			return readableEventContext;
		}
		if (ContainsAnyIgnoreCase(lifeStatus, "已死亡"))
		{
			readableEventContext.WorkText = lifeStatus;
			readableEventContext.Summary = lifeStatus;
			readableEventContext.EventText = lifeStatus;
			return readableEventContext;
		}
		if (ContainsAnyIgnoreCase(lifeStatus, "正在睡觉"))
		{
			readableEventContext.WorkText = lifeStatus;
			readableEventContext.Summary = lifeStatus;
			readableEventContext.EventText = "睡梦中";
			return readableEventContext;
		}
		FillReadableWorkContext(npc, readableEventContext);
		if (string.IsNullOrEmpty(readableEventContext.WorkText) && string.IsNullOrEmpty(readableEventContext.NpcTargetName) && string.IsNullOrEmpty(readableEventContext.ThingTargetName) && string.IsNullOrEmpty(readableEventContext.LocationText) && string.IsNullOrEmpty(readableEventContext.PlaceText))
		{
			return null;
		}
		readableEventContext.EventText = BuildPromptEventText(readableEventContext);
		readableEventContext.Summary = BuildReadableEventSummary(readableEventContext);
		if (string.IsNullOrEmpty(readableEventContext.Summary))
		{
			readableEventContext.Summary = readableEventContext.WorkText;
		}
		return readableEventContext;
	}

	private static string CollectNpcLifeStatusForPrompt(object npc)
	{
		if (npc == null)
		{
			return "";
		}
		string rawStatus = NormalizeInlineText(FirstNonEmpty(
			ProbeValue(GetFieldOrProperty(npc, "State"), GetFieldOrProperty(npc, "CurrentState"), GetFieldOrProperty(npc, "LifeState"), GetFieldOrProperty(npc, "HealthState"), GetFieldOrProperty(npc, "DownState"), GetFieldOrProperty(npc, "CurDown"), GetFieldOrProperty(npc, "CurState")),
			ProbeValue(GetFieldOrProperty(GetFieldOrProperty(npc, "FightBody"), "State"), GetFieldOrProperty(GetFieldOrProperty(npc, "FightBody"), "CurrentState"), GetFieldOrProperty(GetFieldOrProperty(npc, "FightBody"), "LifeState"), GetFieldOrProperty(GetFieldOrProperty(npc, "FightBody"), "DownState"), GetFieldOrProperty(GetFieldOrProperty(npc, "FightBody"), "CurDown"))));
		if (ContainsAnyIgnoreCase(rawStatus, "已死亡", "死亡", "Dead", "Death"))
		{
			return "已死亡";
		}
		if (ContainsAnyIgnoreCase(rawStatus, "弥留", "濒死", "NearDeath", "Lingering", "Deadly"))
		{
			return "弥留";
		}
		if (ContainsAnyIgnoreCase(rawStatus, "昏迷", "倒地", "Dizzy", "Coma", "Downed", "Down"))
		{
			return ContainsAnyIgnoreCase(rawStatus, "倒地") ? "倒地、昏迷" : "昏迷";
		}
		if (ReadNpcBoolFlag(npc, "IsDeath", "IsDead", "Dead", "Death", "m_IsDeath") || ReadNpcBoolFlag(GetFieldOrProperty(npc, "FightBody"), "IsDeath", "IsDead", "Dead", "Death", "m_IsDeath"))
		{
			return "已死亡";
		}
		if (ReadNpcBoolFlag(npc, "IsLingering", "IsNearDeath", "NearDeath", "IsDeadly", "Deadly", "m_IsLingering") || ReadNpcBoolFlag(GetFieldOrProperty(npc, "FightBody"), "IsLingering", "IsNearDeath", "NearDeath", "IsDeadly", "Deadly"))
		{
			return "弥留";
		}
		if (ReadNpcBoolFlag(npc, "IsDizzy", "Dizzy", "IsComa", "Coma", "IsDowned", "Downed", "IsDown", "Down", "AllDown") || ReadNpcBoolFlag(GetFieldOrProperty(npc, "FightBody"), "IsDizzy", "Dizzy", "IsComa", "Coma", "IsDowned", "Downed", "IsDown", "Down", "AllDown"))
		{
			return "昏迷";
		}
		if (ReadNpcBoolFlag(npc, "IsSleeping", "Sleeping", "Sleep", "IsSleep") || ReadNpcBoolFlag(GetFieldOrProperty(npc, "JobEngine"), "IsSleeping", "Sleeping", "Sleep", "IsSleep"))
		{
			return "正在睡觉";
		}
		return "";
	}

	private static bool ReadNpcBoolFlag(object obj, params string[] names)
	{
		if (obj == null || names == null)
		{
			return false;
		}
		for (int i = 0; i < names.Length; i++)
		{
			string name = names[i];
			if (string.IsNullOrEmpty(name))
			{
				continue;
			}
			if (TryConvertBool(GetFieldOrProperty(obj, name), out var value) && value)
			{
				return true;
			}
			if (TryConvertBool(Invoke(obj, name), out value) && value)
			{
				return true;
			}
			if (!name.StartsWith("Is", StringComparison.Ordinal) && TryConvertBool(Invoke(obj, "Is" + name), out value) && value)
			{
				return true;
			}
			if (!name.StartsWith("Check", StringComparison.Ordinal) && TryConvertBool(Invoke(obj, "Check" + name), out value) && value)
			{
				return true;
			}
		}
		return false;
	}

	private static void FillReadableWorkContext(object npc, ReadableEventContext context)
	{
		if (npc == null || context == null)
		{
			return;
		}
		object jobEngine = GetFieldOrProperty(npc, "JobEngine");
		object curJob = FirstNonNull(GetFieldOrProperty(jobEngine, "CurJob"), GetFieldOrProperty(jobEngine, "curJob"), GetFieldOrProperty(jobEngine, "Job"), GetFieldOrProperty(jobEngine, "job"), GetFieldOrProperty(jobEngine, "m_CurJob"));
		if (curJob == null)
		{
			return;
		}
		string jobType = curJob.GetType().FullName ?? curJob.GetType().Name;
		object jobDefObj = GetFieldOrProperty(curJob, "jobdef");
		string jobDef = GetCleanDisplayText(jobDefObj);
		string cmd = GetCleanDisplayText(GetFieldOrProperty(curJob, "CMD"));
		object itemObj = FirstNonNull(GetFieldOrProperty(curJob, "item"), GetFieldOrProperty(curJob, "Item"));
		object buildingObj = FirstNonNull(GetFieldOrProperty(curJob, "Building"), GetFieldOrProperty(curJob, "building"));
		object plantObj = FirstNonNull(GetFieldOrProperty(curJob, "Plant"), GetFieldOrProperty(curJob, "plant"));
		object mineObj = FirstNonNull(GetFieldOrProperty(curJob, "Mine"), GetFieldOrProperty(curJob, "mine"));
		object animalObj = FirstNonNull(GetFieldOrProperty(curJob, "Animal"), GetFieldOrProperty(curJob, "animal"), GetFieldOrProperty(curJob, "Prey"), GetFieldOrProperty(curJob, "prey"));
		object targetObj = FirstNonNull(GetFieldOrProperty(curJob, "Target"), GetFieldOrProperty(curJob, "target"));
		object fightBody = GetFieldOrProperty(npc, "FightBody");
		object fightTargetObj = ResolveFightTargetThing(FirstNonNull(
			GetFieldOrProperty(fightBody, "_Target"),
			GetFieldOrProperty(fightBody, "Target"),
			GetFieldOrProperty(fightBody, "target"),
			GetFieldOrProperty(fightBody, "FightTarget"),
			GetFieldOrProperty(fightBody, "AttackTarget")));
		string item = GetCleanDisplayText(itemObj);
		string building = GetCleanDisplayText(buildingObj);
		string plant = GetCleanDisplayText(plantObj);
		string mine = GetCleanDisplayText(mineObj);
		string animal = GetCleanDisplayText(animalObj);
		string target = GetCleanDisplayText(targetObj);
		string fightTarget = GetCleanDisplayText(fightTargetObj);
		string nativeJobDesc = GetNativeJobDescForPrompt(curJob);
		if (!string.IsNullOrEmpty(building))
		{
			context.PlaceText = building;
		}
		object npcTargetObj = FirstNonNull(IsNpcLikeObject(fightTargetObj) ? fightTargetObj : null, IsNpcLikeObject(targetObj) ? targetObj : null, IsNpcLikeObject(animalObj) ? animalObj : null);
		string npcTarget = GetCleanDisplayText(npcTargetObj);
		object thingTargetObj = FirstNonNull(
			!IsNpcLikeObject(itemObj) ? itemObj : null,
			!IsNpcLikeObject(plantObj) ? plantObj : null,
			!IsNpcLikeObject(mineObj) ? mineObj : null,
			!IsNpcLikeObject(targetObj) ? targetObj : null,
			!IsNpcLikeObject(animalObj) ? animalObj : null);
		string thingTarget = GetCleanDisplayText(thingTargetObj);
		object locationObj = FirstNonNull(buildingObj, (!IsNpcLikeObject(targetObj) && string.IsNullOrEmpty(thingTarget)) ? targetObj : null);
		string location = FirstNonEmpty(building, GetCleanDisplayText(locationObj));
		context.NpcTarget = npcTargetObj;
		context.NpcTargetName = npcTarget;
		context.ThingTarget = thingTargetObj;
		context.ThingTargetName = thingTarget;
		context.ThingTargetText = FormatRelatedObjectForPrompt(thingTargetObj, thingTarget);
		context.LocationTarget = locationObj;
		context.LocationText = location;
		bool combatLikeRaw = ContainsAnyIgnoreCase(jobType + " " + jobDef + " " + nativeJobDesc, "战斗", "施放", "攻击", "Fight", "Attack", "Magic", "Cast");
		bool combatLike = combatLikeRaw && !string.IsNullOrEmpty(npcTarget);
		string objName = FirstNonEmpty(npcTarget, thingTarget, location);
		object objRef = FirstNonNull(npcTargetObj, thingTargetObj, locationObj);
		context.ObjectName = objName;
		context.ObjectRef = objRef;
		context.ObjectDefId = GetDefinitionId(FirstNonNull(GetFieldOrProperty(objRef, "def"), objRef));
		context.ObjectText = FirstNonEmpty(context.ThingTargetText, FormatRelatedObjectForPrompt(objRef, objName));
		context.ActionCategory = ClassifyReadableAction(jobType, jobDef, cmd, nativeJobDesc, combatLike, combatLikeRaw);
		if (!string.IsNullOrEmpty(nativeJobDesc) && (!combatLikeRaw || combatLike))
		{
			context.WorkText = nativeJobDesc;
		}
		if (string.IsNullOrEmpty(context.WorkText) && jobType.IndexOf("JobEatFood", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			context.WorkText = string.IsNullOrEmpty(objName) ? "正在吃东西" : ("正在吃" + objName);
		}
		else if (string.IsNullOrEmpty(context.WorkText) && jobType.IndexOf("JobDrink", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			context.WorkText = string.IsNullOrEmpty(objName) ? "正在饮水" : ("正在饮用" + objName);
		}
		else if (string.IsNullOrEmpty(context.WorkText) && jobType.IndexOf("JobRefiningFabao", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			context.WorkText = string.IsNullOrEmpty(objName) ? "正在炼制法宝" : ("正在将" + objName + "炼成法宝");
		}
		else if (string.IsNullOrEmpty(context.WorkText) && jobType.IndexOf("JobPractice", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			context.WorkText = "正在修炼";
		}
		else if (string.IsNullOrEmpty(context.WorkText) && jobType.IndexOf("JobBrokenNeck", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			context.WorkText = "正在突破";
		}
		else if (string.IsNullOrEmpty(context.WorkText) && jobType.IndexOf("JobCutoff", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			context.WorkText = string.IsNullOrEmpty(objName) ? "正在砍伐" : ("正在砍伐" + objName);
		}
		else if (string.IsNullOrEmpty(context.WorkText) && jobType.IndexOf("JobMine", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			context.WorkText = string.IsNullOrEmpty(objName) ? "正在挖矿" : ("正在挖掘" + objName);
		}
		else if (string.IsNullOrEmpty(context.WorkText) && (jobType.IndexOf("JobHunt", StringComparison.OrdinalIgnoreCase) >= 0 || jobType.IndexOf("JobHunting", StringComparison.OrdinalIgnoreCase) >= 0))
		{
			context.WorkText = string.IsNullOrEmpty(objName) ? "正在狩猎" : ("正在狩猎" + objName);
		}
		else if (string.IsNullOrEmpty(context.WorkText) && (jobType.IndexOf("JobSleep", StringComparison.OrdinalIgnoreCase) >= 0 || jobType.IndexOf("JobRest", StringComparison.OrdinalIgnoreCase) >= 0 || jobDef.IndexOf("睡", StringComparison.Ordinal) >= 0 || jobDef.IndexOf("休息", StringComparison.Ordinal) >= 0))
		{
			context.WorkText = "正在睡觉";
			context.NpcTarget = null;
			context.NpcTargetName = "";
			context.ThingTarget = null;
			context.ThingTargetName = "";
			context.ThingTargetText = "";
			context.LocationTarget = null;
			context.LocationText = "";
			context.ObjectName = "";
			context.ObjectRef = null;
			context.ObjectDefId = "";
			context.ObjectText = "";
		}
		else if (string.IsNullOrEmpty(context.WorkText) && jobType.IndexOf("JobMakeItem", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			context.WorkText = BuildMakeItemWorkText(objName, jobDef, cmd);
		}
		else if (string.IsNullOrEmpty(context.WorkText) && !string.IsNullOrEmpty(jobDef))
		{
			context.WorkText = "正在" + jobDef;
		}
		if (string.IsNullOrEmpty(context.WorkText) && !string.IsNullOrEmpty(objName))
		{
			context.WorkText = "正在处理" + objName;
		}
		context.ActionText = NormalizeEventActionText(context.WorkText);
	}

	private static string ClassifyReadableAction(string jobType, string jobDef, string cmd, string nativeJobDesc, bool combatLike, bool combatLikeRaw)
	{
		string text = (jobType ?? "") + " " + (jobDef ?? "") + " " + (cmd ?? "") + " " + (nativeJobDesc ?? "");
		if (combatLike)
		{
			return "战斗";
		}
		if (ContainsAnyIgnoreCase(text, "娱乐", "棋", "琴", "Play", "Fun", "GetFun"))
		{
			return "娱乐";
		}
		if (ContainsAnyIgnoreCase(text, "吃", "进食", "饮", "Eat", "Drink"))
		{
			return "进食";
		}
		if (ContainsAnyIgnoreCase(text, "离开", "Leave"))
		{
			return "离开";
		}
		if (ContainsAnyIgnoreCase(text, "闲逛", "发呆", "Wander", "Free"))
		{
			return "闲逛";
		}
		if (ContainsAnyIgnoreCase(text, "前往", "Move", "Goto"))
		{
			return "移动";
		}
		if (combatLikeRaw)
		{
			return "行动";
		}
		return "";
	}

	private static string GetNativeJobDescForPrompt(object curJob)
	{
		string text = NormalizeInlineText(Convert.ToString(FirstNonNull(GetFieldOrProperty(curJob, "Desc"), GetFieldOrProperty(curJob, "desc"), GetFieldOrProperty(curJob, "Description"), Invoke(curJob, "GetDesc"), Invoke(curJob, "GetDescription")), CultureInfo.InvariantCulture));
		if (string.IsNullOrEmpty(text) || text == "0" || text == "False" || text == "false" || text == "None" || text == "none" || text == "null")
		{
			return "";
		}
		if (text.IndexOf("XiaWorld.", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("System.", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return "";
		}
		return text;
	}

	private static string LastTypeName(string typeName)
	{
		string text = typeName ?? "";
		int index = text.LastIndexOf('.');
		if (index >= 0 && index + 1 < text.Length)
		{
			return text.Substring(index + 1);
		}
		return text;
	}

	private static string BuildMakeItemWorkText(string objectName, string jobDef, string cmd)
	{
		string text = FirstNonEmpty(objectName, jobDef);
		if (ContainsIgnoreCase(jobDef + cmd, "Sew") || jobDef.IndexOf("缝", StringComparison.Ordinal) >= 0 || cmd.IndexOf("缝", StringComparison.Ordinal) >= 0)
		{
			return string.IsNullOrEmpty(text) ? "正在缝制衣物" : ("正在缝制" + text);
		}
		if (ContainsIgnoreCase(jobDef + cmd, "Smith") || jobDef.IndexOf("锻", StringComparison.Ordinal) >= 0 || cmd.IndexOf("锻", StringComparison.Ordinal) >= 0)
		{
			return string.IsNullOrEmpty(text) ? "正在锻造物品" : ("正在锻造" + text);
		}
		if (jobDef.IndexOf("符", StringComparison.Ordinal) >= 0 || cmd.IndexOf("符", StringComparison.Ordinal) >= 0)
		{
			return string.IsNullOrEmpty(text) ? "正在绘制符咒" : ("正在绘制" + text);
		}
		return string.IsNullOrEmpty(text) ? "正在制作物品" : ("正在制作" + text);
	}

	private static string FormatRelatedObjectForPrompt(object obj, string fallbackName)
	{
		string name = FirstNonEmpty(GetCleanDisplayText(obj), fallbackName);
		if (string.IsNullOrEmpty(name))
		{
			return "";
		}
		string desc = GetThingOriginalDescription(obj);
		if (string.IsNullOrEmpty(desc))
		{
			return name;
		}
		return name + "（物品介绍：" + desc + "）";
	}

	private static object GetThingDefinition(object obj)
	{
		if (obj == null)
		{
			return null;
		}
		object def = FirstNonNull(
			GetFieldOrProperty(obj, "def"),
			GetFieldOrProperty(obj, "Def"),
			GetFieldOrProperty(obj, "ThingDef"),
			GetFieldOrProperty(obj, "thingDef"),
			GetFieldOrProperty(obj, "BaseDef"),
			Invoke(obj, "GetDef"));
		return def ?? obj;
	}

	private static string GetThingOriginalDescription(object obj)
	{
		object def = GetThingDefinition(obj);
		string text = FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(def, "Desc"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(def, "desc"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(def, "Description"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(def, "description"), CultureInfo.InvariantCulture),
			Convert.ToString(Invoke(def, "GetDesc"), CultureInfo.InvariantCulture),
			Convert.ToString(Invoke(def, "GetDescription"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(obj, "Desc"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(obj, "desc"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(obj, "Description"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(obj, "description"), CultureInfo.InvariantCulture),
			Convert.ToString(Invoke(obj, "GetDesc"), CultureInfo.InvariantCulture),
			Convert.ToString(Invoke(obj, "GetDescription"), CultureInfo.InvariantCulture));
		text = NormalizeInlineText(text);
		if (string.IsNullOrEmpty(text) || text == "Desc." || text == "Desc" || text == "Description" || text.IndexOf("XiaWorld.", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("System.", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return "";
		}
		return TrimToLength(text, 180);
	}

	private static string DecodeBasicXmlEntities(string text)
	{
		return (text ?? "")
			.Replace("&lt;", "<")
			.Replace("&gt;", ">")
			.Replace("&quot;", "\"")
			.Replace("&apos;", "'")
			.Replace("&amp;", "&");
	}

	private static string GetGameRootDir()
	{
		try
		{
			string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "";
			for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
			{
				if (Directory.Exists(Path.Combine(dir, "Settings")) && Directory.Exists(Path.Combine(dir, "Mods")))
				{
					return dir;
				}
				dir = Path.GetDirectoryName(dir);
			}
		}
		catch
		{
		}
		return "";
	}

	private static string NormalizeInlineText(string text)
	{
		text = StripRichText(text ?? "").Trim();
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		text = Regex.Replace(text, "\\s+", " ");
		return text.Trim();
	}

	private static string BuildReadableEventSummary(string objectName, string workText)
	{
		string text = FirstNonEmpty(workText, "");
		if (!string.IsNullOrEmpty(text))
		{
			return text;
		}
		return string.IsNullOrEmpty(objectName) ? "" : ("正在处理" + objectName);
	}

	private static string BuildReadableEventSummary(ReadableEventContext context)
	{
		if (context == null)
		{
			return "";
		}
		return FirstNonEmpty(context.EventText, context.WorkText, context.ThingTargetName, context.LocationText);
	}

	private static string BuildPromptEventText(ReadableEventContext context)
	{
		if (context == null)
		{
			return "";
		}
		string action = NormalizeEventActionText(context.WorkText);
		string category = NormalizeInlineText(context.ActionCategory);
		string npc = NormalizeEventObjectText(context.NpcTargetName);
		string thing = NormalizeEventObjectText(context.ThingTargetName);
		string location = NormalizeEventObjectText(FirstNonEmpty(context.LocationText, context.PlaceText));
		if (SameText(category, "战斗") || ContainsAnyIgnoreCase(action, "施放", "攻击", "战斗", "迎敌"))
		{
			return !string.IsNullOrEmpty(npc) ? ("正在与" + npc + "交战") : "正在参与战斗";
		}
		if (SameText(category, "娱乐"))
		{
			if (ContainsAnyIgnoreCase(action, "前往", "走向", "去往"))
			{
				return "正在前往" + FirstNonEmpty(location, thing, "目标地点");
			}
			if (ContainsAnyIgnoreCase(action, "下棋") || ContainsAnyIgnoreCase(thing + location, "棋"))
			{
				return string.IsNullOrEmpty(location) ? "正在下棋" : ("正在" + location + "下棋");
			}
			if (ContainsAnyIgnoreCase(action, "琴") || ContainsAnyIgnoreCase(thing + location, "琴"))
			{
				return string.IsNullOrEmpty(location) ? "正在听琴或弹琴" : ("正在前往" + location);
			}
			return !string.IsNullOrEmpty(location) ? ("正在前往" + location) : MakeStandaloneEventActionReadable(action);
		}
		if (SameText(category, "进食"))
		{
			return !string.IsNullOrEmpty(thing) ? ("正在吃" + thing) : "正在进食";
		}
		if (ContainsAnyIgnoreCase(action, "前往", "走向", "去往") || SameText(category, "移动"))
		{
			string target = FirstNonEmpty(npc, thing, location);
			return string.IsNullOrEmpty(target) ? "正在移动" : ("正在前往" + target);
		}
		if (SameText(category, "离开"))
		{
			string target = FirstNonEmpty(npc, thing, location);
			return string.IsNullOrEmpty(target) ? "正在离开" : ("正在离开，并前往" + target);
		}
		if (SameText(category, "闲逛"))
		{
			return !string.IsNullOrEmpty(location) ? ("正在" + location + "附近闲逛") : MakeStandaloneEventActionReadable(action);
		}
		if (!string.IsNullOrEmpty(action) && !string.IsNullOrEmpty(thing))
		{
			return action + thing;
		}
		if (!string.IsNullOrEmpty(action) && !string.IsNullOrEmpty(location))
		{
			if (ContainsAnyIgnoreCase(action, "前往", "去往", "走向"))
			{
				return "正在前往" + location;
			}
			return action + location;
		}
		if (!string.IsNullOrEmpty(action))
		{
			return MakeStandaloneEventActionReadable(action);
		}
		if (!string.IsNullOrEmpty(thing))
		{
			return "正在处理" + thing;
		}
		if (!string.IsNullOrEmpty(location))
		{
			return "正在前往" + location;
		}
		return MakeStandaloneEventActionReadable(NormalizeEventActionText(context.Summary));
	}

	private static string NormalizeEventActionText(string value)
	{
		string text = NormalizeInlineText(value);
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		text = text.Replace("..", "").Replace("...", "").Replace("。", "");
		text = Regex.Replace(text, "^\\((?<inner>[^)）]+)\\)", "${inner}");
		text = Regex.Replace(text, "^(战斗中|娱乐|闲逛|离开|吃东西|进食)(?=前往[:：])", "");
		text = Regex.Replace(text, "^(娱乐|吃东西)(?=娱乐[:：]|进食$)", "");
		text = Regex.Replace(text, "^(战斗中)(?=前往)", "");
		if (text.StartsWith("正在", StringComparison.Ordinal))
		{
			text = text.Substring(2).Trim();
		}
		text = Regex.Replace(text, "(东西|物品|对象|目标)$", "");
		text = Regex.Replace(text, "\\s+", "");
		return text.Trim('，', '。', '；', ':', '：', '.');
	}

	private static string MakeStandaloneEventActionReadable(string action)
	{
		string text = NormalizeEventActionText(action);
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		text = text.Replace("目标点", "目标地点");
		if (ContainsAnyIgnoreCase(text, "闲逛前往"))
		{
			return "正在闲逛，并前往目标地点";
		}
		if (ContainsAnyIgnoreCase(text, "离开前往"))
		{
			string target = text.Substring(text.IndexOf("离开前往", StringComparison.Ordinal) + "离开前往".Length);
			return string.IsNullOrEmpty(target) ? "正在离开" : ("正在离开，并前往" + target);
		}
		if (ContainsAnyIgnoreCase(text, "闲逛发呆"))
		{
			return "正在闲逛发呆";
		}
		if (ContainsAnyIgnoreCase(text, "离开犹豫不决"))
		{
			return "正在犹豫是否离开";
		}
		if (text.StartsWith("前往", StringComparison.Ordinal))
		{
			return "正在" + text;
		}
		if (text.StartsWith("离开", StringComparison.Ordinal))
		{
			return "正在" + text;
		}
		if (text.StartsWith("闲逛", StringComparison.Ordinal))
		{
			return "正在" + text;
		}
		if (text.StartsWith("处理", StringComparison.Ordinal) || text.StartsWith("睡梦", StringComparison.Ordinal) || text.EndsWith("中", StringComparison.Ordinal))
		{
			return text;
		}
		if (!text.StartsWith("正在", StringComparison.Ordinal) && !ContainsAnyIgnoreCase(text, "弥留", "昏迷", "死亡"))
		{
			return "正在" + text;
		}
		return text;
	}

	private static string NormalizeEventObjectText(string value)
	{
		string text = NormalizeInlineText(value);
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		int index = text.IndexOf('（');
		if (index > 0)
		{
			text = text.Substring(0, index);
		}
		return text.Trim();
	}

	private static string CollectSelfContext(object npc)
	{
		List<string> list = new List<string>();
		object fieldOrProperty = GetFieldOrProperty(npc, "PropertyMgr");
		AddRaceParts(list, npc);
		object fieldOrProperty2 = GetFieldOrProperty(GetFieldOrProperty(fieldOrProperty, "Practice"), "Gong");
		object fieldOrProperty3 = GetFieldOrProperty(GetFieldOrProperty(fieldOrProperty, "Practice"), "GongStateLevel");
		AddPart(list, "gong", GetDisplayName(fieldOrProperty2));
		AddPart(list, "stage", GetNpcGongStageLevelText(npc, fieldOrProperty3));
		AddPart(list, "features", CollectObjectNames(GetFieldOrProperty(fieldOrProperty, "FeatureList"), 8));
		if (list.Count != 0)
		{
			return string.Join("; ", list.ToArray());
		}
		return "none";
	}

	private static void AddRaceParts(List<string> parts, object npc)
	{
		string raceDefName;
		string text = GetNpcRaceText(npc, out raceDefName);
		if (!IsHumanRace(raceDefName, text))
		{
			AddPart(parts, "race", text);
			AddPart(parts, "behavior", RaceBehaviorHint(raceDefName, text));
		}
	}

	private static bool IsHumanRace(string raceDefName, string raceDisplayName)
	{
		if (!string.IsNullOrEmpty(raceDefName + raceDisplayName) && !(raceDefName == "Human") && !(raceDisplayName == "人族"))
		{
			return raceDisplayName == "人";
		}
		return true;
	}

	private static string RaceDisplayNameFromDefName(string raceDefName)
	{
		return raceDefName switch
		{
			"YGRabbit" => "兔族", 
			"YGChicken" => "鸡族", 
			"YGWolf" => "狼族", 
			"YGSnake" => "蛇族", 
			"YGBoar" => "猪族", 
			"YGBear" => "熊族", 
			"YGTurtle" => "龟族", 
			"YGFrog" => "蛙族", 
			"YGCat" => "猫族", 
			"YGCattle" => "牛族", 
			"YGTiger" => "虎族", 
			_ => "", 
		};
	}

	private static string NormalizeRaceDisplayForPrompt(string raceDisplayName)
	{
		string text = NormalizeInlineText(raceDisplayName);
		if (text.EndsWith("妖", StringComparison.Ordinal))
		{
			return text.Substring(0, text.Length - 1) + "族";
		}
		return text;
	}

	private static string RaceBehaviorHint(string raceDefName, string raceDisplayName)
	{
		string text = raceDisplayName ?? "";
		switch (text)
		{
		case "猫族":
			return "猫族，可偶尔用“喵”；警惕或生气时可轻写“哈气”";
		case "牛族":
			return "牛族，可偶尔用“哞”，语气沉稳朴实";
		case "兔族":
			return "兔族，语气轻快谨慎";
		case "鸡族":
			return "鸡族，语气敏捷利落";
		case "狼族":
			return "狼族，语气警觉克制";
		case "蛇族":
			return "蛇族，语气阴柔沉静";
		case "猪族":
			return "猪族，语气直率厚重";
		case "熊族":
			return "熊族，语气沉厚缓慢";
		case "龟族":
			return "龟族，语气稳重迟缓";
		case "蛙族":
			return "蛙族，语气湿润跳脱";
		case "虎族":
			return "虎族，语气威严直接";
		default:
		{
			string text2 = RaceDisplayNameFromDefName(raceDefName);
			if (!string.IsNullOrEmpty(text2) && !(text2 == text))
			{
				return RaceBehaviorHint("", text2);
			}
			return "";
		}
		}
	}

	private static string GetNpcGongStageLevelText(object npc, object gongStateLevel)
	{
		object fieldOrProperty = GetFieldOrProperty(npc, "GongKind");
		object obj = Invoke(TypeByName("XiaWorld.GameDefine"), "GetGongStageLevelTxt", gongStateLevel, fieldOrProperty);
		string displayName = GetDisplayName(obj);
		if (IsNoneStageText(displayName))
		{
			return ShouldTreatNoneStageAsMortal(npc) ? "凡人" : "";
		}
		if (!string.IsNullOrEmpty(displayName))
		{
			return displayName;
		}
		string text = Convert.ToString(gongStateLevel, CultureInfo.InvariantCulture);
		return text switch
		{
			"Qi" => "练气期", 
			"Gold" => "结丹期", 
			"God" => "元神期", 
			"None" => ShouldTreatNoneStageAsMortal(npc) ? "凡人" : "", 
			"" => ShouldTreatNoneStageAsMortal(npc) ? "凡人" : "",
			_ => text, 
		};
	}

	private static bool ShouldTreatNoneStageAsMortal(object npc)
	{
		string raceDefName;
		string raceDisplayName = GetNpcRaceText(npc, out raceDefName);
		return IsHumanRace(raceDefName, raceDisplayName);
	}

	private static bool IsNoneStageText(string text)
	{
		text = (text ?? "").Trim();
		return string.IsNullOrEmpty(text) || string.Equals(text, "无", StringComparison.OrdinalIgnoreCase) || string.Equals(text, "None", StringComparison.OrdinalIgnoreCase) || string.Equals(text, "none", StringComparison.OrdinalIgnoreCase);
	}

	private static string CollectIdentityProfile(object npc)
	{
		if (npc == null)
		{
			return "";
		}
		int cacheKey = GetNpcKey(npc);
		if (cacheKey <= 0)
		{
			cacheKey = RuntimeHelpers.GetHashCode(npc);
		}
		float now = Time.realtimeSinceStartup;
		CachedIdentityProfile cached;
		if (cacheKey > 0 && IdentityProfileCache.TryGetValue(cacheKey, out cached) && cached != null && cached.UntilRealtime > now)
		{
			return cached.Profile ?? "";
		}
		string profile = CollectIdentityProfileUncached(npc);
		if (cacheKey > 0)
		{
			IdentityProfileCache[cacheKey] = new CachedIdentityProfile
			{
				Profile = profile,
				UntilRealtime = now + 30f
			};
		}
		return profile;
	}

	private static string CollectIdentityProfileUncached(object npc)
	{
		EnsureProfileMappingsLoaded();
		string name = GetNpcName(npc);
		string customDesc = CollectCustomNpcDescription(npc, name);
		if (!string.IsNullOrEmpty(customDesc))
		{
			return "角色介绍：" + customDesc;
		}
		if (!string.IsNullOrEmpty(name))
		{
			string mappedCustomDesc = LookupCustomNpcInfoDescription(name);
			if (!string.IsNullOrEmpty(mappedCustomDesc))
			{
				return "角色介绍：" + mappedCustomDesc;
			}
		}
		if (!string.IsNullOrEmpty(name) && OfficialReincarnatorProfiles.TryGetValue(name, out var officialProfile))
		{
			return officialProfile;
		}
		return CollectRandomBackstoryProfile(npc);
	}

	private static string CollectCustomNpcDescription(object npc, string npcName)
	{
		object propertyMgr = GetFieldOrProperty(npc, "PropertyMgr");
		string desc = FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(propertyMgr, "Desc")),
			Convert.ToString(GetFieldOrProperty(propertyMgr, "desc")),
			Convert.ToString(GetFieldOrProperty(npc, "Desc")),
			Convert.ToString(GetFieldOrProperty(npc, "desc")),
			Convert.ToString(GetFieldOrProperty(propertyMgr, "NpcDesc")),
			Convert.ToString(GetFieldOrProperty(npc, "NpcDesc")),
			Convert.ToString(GetFieldOrProperty(propertyMgr, "Description")),
			Convert.ToString(GetFieldOrProperty(npc, "Description")),
			Convert.ToString(GetFieldOrProperty(propertyMgr, "Introduce")),
			Convert.ToString(GetFieldOrProperty(npc, "Introduce")),
			Convert.ToString(GetFieldOrProperty(propertyMgr, "Intro")),
			Convert.ToString(GetFieldOrProperty(npc, "Intro")));
		desc = StripRichText(desc ?? "").Trim();
		if (string.IsNullOrEmpty(desc) || desc.Length > 220)
		{
			return "";
		}
		return desc;
	}

	private static string CollectRandomBackstoryProfile(object npc)
	{
		object propertyMgr = GetFieldOrProperty(npc, "PropertyMgr");
		object backStory = GetFieldOrProperty(propertyMgr, "BackStory");
		List<string> parts = new List<string>();
		if (backStory is IEnumerable enumerable && !(backStory is string))
		{
			int index = 0;
			foreach (object item in enumerable)
			{
				index++;
				string raw = Convert.ToString(GetDictionaryValue(item), CultureInfo.InvariantCulture);
				if (string.IsNullOrEmpty(raw))
				{
					raw = Convert.ToString(item, CultureInfo.InvariantCulture);
				}
				string description = ResolveBackStoryDescription(raw);
				if (string.IsNullOrEmpty(description))
				{
					continue;
				}
				if (index == 1)
				{
					parts.Add("出身：" + description);
				}
				else if (index == 2)
				{
					parts.Add("经历：" + description);
				}
			}
		}
		string features = SummarizeRandomNpcFeatures(propertyMgr);
		if (!string.IsNullOrEmpty(features))
		{
			parts.Add(features);
		}
		string result = string.Join("\n", parts.ToArray());
		return result;
	}

	private static string SummarizeRandomNpcFeatures(object propertyMgr)
	{
		List<FeatureIdentity> features = CollectFeatureIdentities(GetFieldOrProperty(propertyMgr, "FeatureList"), int.MaxValue);
		if (features.Count == 0)
		{
			return "";
		}
		List<string> lines = new List<string>();
		foreach (FeatureIdentity feature in features)
		{
			if (feature == null)
			{
				continue;
			}
			string text = FirstNonEmpty(feature.Text, feature.Name);
			if (IsGenericFeatureText(text))
			{
				continue;
			}
			if (!string.IsNullOrEmpty(text) && !lines.Contains(text))
			{
				lines.Add(text);
			}
		}
		if (lines.Count == 0)
		{
			return "";
		}
		StringBuilder builder = new StringBuilder();
		builder.AppendLine("特性：");
		for (int i = 0; i < lines.Count; i++)
		{
			builder.Append("  ").Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append(". ").Append(lines[i]);
			if (i + 1 < lines.Count)
			{
				builder.AppendLine();
			}
		}
		return builder.ToString();
	}

	private static string CollectGongStage(object npc)
	{
		object practice = GetFieldOrProperty(GetFieldOrProperty(npc, "PropertyMgr"), "Practice");
		return GetNpcGongStageLevelText(npc, GetFieldOrProperty(practice, "GongStateLevel"));
	}

	private static string CollectGongName(object npc)
	{
		object propertyMgr = GetFieldOrProperty(npc, "PropertyMgr");
		object practice = GetFieldOrProperty(propertyMgr, "Practice");
		object gong = FirstNonNull(
			GetFieldOrProperty(practice, "Gong"),
			GetFieldOrProperty(npc, "Gong"),
			GetFieldOrProperty(npc, "GongKind"));
		string name = NormalizeInlineText(StripRichText(GetDisplayName(gong)));
		if (!string.IsNullOrEmpty(name) && !IsUnhelpfulRawValue(name) && !IsNoneStageText(name))
		{
			return name;
		}
		name = NormalizeInlineText(StripRichText(FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(practice, "GongName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(npc, "GongName"), CultureInfo.InvariantCulture),
			Convert.ToString(GetFieldOrProperty(npc, "GongKind"), CultureInfo.InvariantCulture))));
		if (string.IsNullOrEmpty(name) || IsUnhelpfulRawValue(name) || IsNoneStageText(name))
		{
			return "";
		}
		return name;
	}

	private static string CollectEquippedAttackFabaoNames(object npc)
	{
		if (npc == null)
		{
			return "";
		}
		List<string> names = new List<string>();
		CollectAttackFabaoNamesFromFightBody(npc, names);
		CollectAttackFabaoNamesFromSlots(npc, names);
		CollectAttackFabaoNamesFromContainers(npc, names);
		string summary = string.Join("、", names.ToArray());
		if (string.IsNullOrEmpty(summary))
		{
			Log("FABAO_SCAN_EMPTY npc=" + SafeLine(GetNpcName(npc)) + "; fields=" + SafeLine(DescribeFabaoLikeFields(npc)));
		}
		else
		{
			Log("FABAO_SCAN npc=" + SafeLine(GetNpcName(npc)) + "; names=" + SafeLine(summary));
		}
		return summary;
	}

	private static void CollectAttackFabaoNamesFromFightBody(object npc, List<string> names)
	{
		object fightBody = GetFieldOrProperty(npc, "FightBody");
		if (fightBody == null)
		{
			return;
		}
		AddFabaoNameById(names, GetFieldOrProperty(fightBody, "FabaoID"));
		object ids = GetFieldOrProperty(fightBody, "FabaoIDs");
		if (ids is IEnumerable enumerable && !(ids is string))
		{
			foreach (object id in enumerable)
			{
				AddFabaoNameById(names, GetDictionaryValue(id));
				if (names.Count >= 6)
				{
					return;
				}
			}
		}
	}

	private static void CollectAttackFabaoNamesFromSlots(object npc, List<string> names)
	{
		object equipMgr = FirstNonNull(
			GetFieldOrProperty(npc, "Equip"),
			GetFieldOrProperty(npc, "Equips"),
			GetFieldOrProperty(npc, "EquipMgr"),
			GetFieldOrProperty(npc, "Equipment"),
			GetFieldOrProperty(npc, "EquipmentMgr"),
			GetFieldOrProperty(GetFieldOrProperty(npc, "PropertyMgr"), "Equip"),
			GetFieldOrProperty(GetFieldOrProperty(npc, "PropertyMgr"), "EquipMgr"),
			GetFieldOrProperty(GetFieldOrProperty(npc, "PropertyMgr"), "Equipment"));
		string[] slotNames = new string[] { "AtkFabao", "AtkFabao2", "AtkFabao3", "AtkFabao4", "AtkFabao5", "AtkFabao6" };
		for (int i = 0; i < slotNames.Length; i++)
		{
			string slotName = slotNames[i];
			object slot = ParseEnumValue(TypeByName("XiaWorld.g_emEquipType"), slotName);
			AddFabaoName(names, FirstNonNull(
				Invoke(equipMgr, "GetEquip", slot),
				Invoke(equipMgr, "GetEquipReal", slot),
				Invoke(equipMgr, "GetEquipment", slot),
				Invoke(equipMgr, "GetItem", slot),
				Invoke(equipMgr, "GetFabao", slot),
				GetFieldOrProperty(equipMgr, slotName),
				GetFieldOrProperty(npc, slotName),
				GetFieldOrProperty(GetFieldOrProperty(npc, "PropertyMgr"), slotName)));
			if (names.Count >= 6)
			{
				return;
			}
		}
		CollectFabaoNamesFromEquipMap(equipMgr, names);
		CollectFabaoNamesFromEquipAll(equipMgr, names);
	}

	private static void CollectFabaoNamesFromEquipAll(object equipMgr, List<string> names)
	{
		if (equipMgr == null || names == null || names.Count >= 6)
		{
			return;
		}
		object all = FirstNonNull(
			Invoke(equipMgr, "GetEquipAll", true, false),
			Invoke(equipMgr, "GetEquipAll", false, false),
			Invoke(equipMgr, "GetEquipAll", true, true),
			Invoke(equipMgr, "GetEquipAll", false, true));
		IEnumerable enumerable = all as IEnumerable;
		if (enumerable == null || all is string)
		{
			return;
		}
		foreach (object item in enumerable)
		{
			if (!IsFabaoItem(item))
			{
				continue;
			}
			AddFabaoName(names, item);
			if (names.Count >= 6)
			{
				return;
			}
		}
	}

	private static void CollectFabaoNamesFromEquipMap(object equipMgr, List<string> names)
	{
		if (equipMgr == null || names == null || names.Count >= 6)
		{
			return;
		}
		object map = GetFieldOrProperty(equipMgr, "m_mapEquips");
		IEnumerable enumerable = map as IEnumerable;
		if (enumerable == null || map is string)
		{
			return;
		}
		foreach (object entry in enumerable)
		{
			object key = GetFieldOrProperty(entry, "Key");
			if (!IsAttackFabaoEquipKey(key))
			{
				continue;
			}
			AddFabaoName(names, GetDictionaryValue(entry));
			if (names.Count >= 6)
			{
				return;
			}
		}
	}

	private static bool IsAttackFabaoEquipKey(object key)
	{
		if (!TryConvertInt(key, out int value))
		{
			return false;
		}
		return value == 2 || (value >= 81 && value <= 85);
	}

	private static void CollectAttackFabaoNamesFromContainers(object npc, List<string> names)
	{
		object propertyMgr = GetFieldOrProperty(npc, "PropertyMgr");
		object[] containers = new object[]
		{
			GetFieldOrProperty(npc, "Fabao"),
			GetFieldOrProperty(npc, "Fabaos"),
			GetFieldOrProperty(npc, "FabaoList"),
			GetFieldOrProperty(npc, "m_lisFabao"),
			GetFieldOrProperty(propertyMgr, "Fabao"),
			GetFieldOrProperty(propertyMgr, "Fabaos"),
			GetFieldOrProperty(propertyMgr, "FabaoList")
		};
		for (int i = 0; i < containers.Length; i++)
		{
			object container = containers[i];
			if (container == null || container is string)
			{
				continue;
			}
			if (container is IEnumerable enumerable)
			{
				foreach (object item in enumerable)
				{
					AddFabaoName(names, GetDictionaryValue(item));
					if (names.Count >= 6)
					{
						return;
					}
				}
			}
			else
			{
				AddFabaoName(names, container);
			}
			if (names.Count >= 6)
			{
				return;
			}
		}
	}

	private static void AddFabaoName(List<string> names, object value)
	{
		if (names == null || names.Count >= 6 || value == null)
		{
			return;
		}
		if (IsFabaoItem(value))
		{
			string itemName = NormalizeInlineText(GetCleanDisplayText(value));
			if (!string.IsNullOrEmpty(itemName) && !IsUnhelpfulRawValue(itemName) && !LooksLikeTypeName(itemName))
			{
				AddFabaoNameText(names, itemName);
				return;
			}
		}
		object thing = FirstNonNull(
			GetFieldOrProperty(value, "Thing"),
			GetFieldOrProperty(value, "thing"),
			GetFieldOrProperty(value, "Item"),
			GetFieldOrProperty(value, "item"),
			GetFieldOrProperty(value, "Value"),
			value);
		string name = NormalizeInlineText(GetCleanDisplayText(thing));
		if (string.IsNullOrEmpty(name) || IsUnhelpfulRawValue(name) || LooksLikeTypeName(name))
		{
			return;
		}
		AddFabaoNameText(names, name);
	}

	private static bool IsFabaoItem(object item)
	{
		if (item == null)
		{
			return false;
		}
		object value = FirstNonNull(GetFieldOrProperty(item, "IsFaBao"), GetFieldOrProperty(item, "IsFabao"), Invoke(item, "get_IsFaBao"), Invoke(item, "get_IsFabao"));
		if (value != null && TryConvertBool(value, out bool isFabao))
		{
			return isFabao;
		}
		return GetFieldOrProperty(item, "Fabao") != null || GetFieldOrProperty(item, "FabaoAcriveData") != null;
	}

	private static void AddFabaoNameText(List<string> names, string name)
	{
		if (names == null || names.Count >= 6)
		{
			return;
		}
		name = NormalizeInlineText(name);
		if (string.IsNullOrEmpty(name) || IsUnhelpfulRawValue(name) || LooksLikeTypeName(name))
		{
			return;
		}
		for (int i = 0; i < names.Count; i++)
		{
			if (SameText(names[i], name))
			{
				return;
			}
		}
		names.Add(name);
	}

	private static string MergeFabaoNameText(string existing, string incoming)
	{
		List<string> names = new List<string>();
		AddFabaoNamesFromText(names, existing);
		AddFabaoNamesFromText(names, incoming);
		return string.Join("、", names.ToArray());
	}

	private static void AddFabaoNamesFromText(List<string> names, string text)
	{
		text = NormalizeInlineText(text);
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		string[] parts = text.Split(new char[] { '、', ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < parts.Length; i++)
		{
			AddFabaoNameText(names, parts[i]);
			if (names.Count >= 6)
			{
				return;
			}
		}
	}

	private static string ExtractFabaoInstanceName(object fabao)
	{
		object item = FirstNonNull(
			GetFieldOrProperty(fabao, "FromItem"),
			GetFieldOrProperty(fabao, "fromItem"),
			GetFieldOrProperty(fabao, "Item"),
			GetFieldOrProperty(fabao, "item"),
			GetFieldOrProperty(fabao, "Thing"),
			GetFieldOrProperty(fabao, "thing"),
			GetFieldOrProperty(fabao, "SourceItem"),
			GetFieldOrProperty(fabao, "sourceItem"),
			GetFieldOrProperty(fabao, "BaseThing"),
			GetFieldOrProperty(fabao, "baseThing"),
			GetFieldOrProperty(fabao, "OwnerItem"),
			GetFieldOrProperty(fabao, "ownerItem"));
		string name = FirstNonEmpty(
			GetCleanDisplayText(GetFieldOrProperty(fabao, "FromItem")),
			GetCleanDisplayText(GetFieldOrProperty(fabao, "fromItem")),
			GetCleanDisplayText(item),
			GetCleanDisplayText(GetFieldOrProperty(fabao, "FabaoData")),
			GetCleanDisplayText(GetFieldOrProperty(fabao, "Data")),
			GetCleanDisplayText(GetFieldOrProperty(fabao, "def")),
			GetCleanDisplayText(fabao));
		return NormalizeInlineText(name);
	}

	private static void AddFabaoNameById(List<string> names, object id)
	{
		if (names == null || names.Count >= 6 || id == null)
		{
			return;
		}
		if (!TryConvertInt(id, out int intId) || intId <= 0)
		{
			return;
		}
		object thingMgr = GetThingMgrInstance();
		object thing = FirstNonNull(
			Invoke(thingMgr, "GetThing", intId),
			Invoke(thingMgr, "FindThing", intId),
			Invoke(thingMgr, "GetItem", intId),
			Invoke(thingMgr, "GetThing", id),
			Invoke(thingMgr, "FindThing", id),
			Invoke(thingMgr, "GetItem", id));
		AddFabaoName(names, thing);
	}

	private static object ParseEnumValue(Type enumType, string name)
	{
		if ((object)enumType == null || string.IsNullOrEmpty(name) || !enumType.IsEnum)
		{
			return null;
		}
		try
		{
			return Enum.Parse(enumType, name);
		}
		catch
		{
			return null;
		}
	}

	private static string DescribeFabaoLikeFields(object npc)
	{
		List<string> parts = new List<string>();
		DescribeObjectMembers(npc, "npc", parts, 12);
		DescribeObjectMembers(GetFieldOrProperty(npc, "PropertyMgr"), "property", parts, 24);
		DescribeObjectMembers(GetFieldOrProperty(npc, "FightBody"), "fight", parts, 40);
		DescribeObjectMembers(GetFieldOrProperty(npc, "Equip"), "equip", parts, 80);
		return string.Join(" | ", parts.ToArray());
	}

	private static string DescribeObjectMembersInline(object obj, string prefix, int limit)
	{
		List<string> parts = new List<string>();
		DescribeObjectMembers(obj, prefix, parts, limit);
		return string.Join(" | ", parts.ToArray());
	}

	private static void DescribeObjectMembers(object obj, string prefix, List<string> parts, int limit)
	{
		if (obj == null || parts == null || parts.Count >= limit)
		{
			return;
		}
		Type type = obj.GetType();
		MemberInfo[] members = type.GetMembers(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		foreach (MemberInfo member in members)
		{
			if (parts.Count >= limit)
			{
				return;
			}
			if (member == null || (member.MemberType != MemberTypes.Field && member.MemberType != MemberTypes.Property))
			{
				continue;
			}
			string name = member.Name ?? "";
			if (!ContainsAnyIgnoreCase(name, "Fabao", "FaBao", "Equip", "Equpt", "Atk", "Weapon", "Item", "Thing", "Data", "Owner", "Name"))
			{
				continue;
			}
			object value = null;
			try
			{
				FieldInfo field = member as FieldInfo;
				PropertyInfo property = member as PropertyInfo;
				if (field != null)
				{
					value = field.GetValue(obj);
				}
				else if (property != null && property.GetIndexParameters().Length == 0)
				{
					value = property.GetValue(obj, null);
				}
			}
			catch
			{
			}
			string text = SummarizeMemberValue(value);
			parts.Add(prefix + "." + name + "=" + text);
		}
	}

	private static string SummarizeMemberValue(object value)
	{
		if (value == null)
		{
			return "null";
		}
		if (value is string)
		{
			return NormalizeInlineText(Convert.ToString(value, CultureInfo.InvariantCulture));
		}
		if (value is IEnumerable enumerable)
		{
			List<string> names = new List<string>();
			int count = 0;
			foreach (object item in enumerable)
			{
				count++;
				if (names.Count < 3)
				{
					string name = GetCleanDisplayText(GetDictionaryValue(item));
					if (!string.IsNullOrEmpty(name))
					{
						names.Add(name);
					}
				}
				if (count >= 8)
				{
					break;
				}
			}
			return "list" + count.ToString(CultureInfo.InvariantCulture) + ":" + string.Join(",", names.ToArray());
		}
		return FirstNonEmpty(GetCleanDisplayText(value), value.GetType().FullName);
	}

	private static void EnsureProfileMappingsLoaded()
	{
		if (profileMappingsLoaded)
		{
			return;
		}
		profileMappingsLoaded = true;
		try
		{
			LoadOfficialProfiles();
			LoadCustomNpcInfoDescriptions();
			Log("PROFILE_MAPPING loaded; official=" + OfficialReincarnatorProfiles.Count.ToString(CultureInfo.InvariantCulture) + "; customNpcInfo=" + CustomNpcInfoDescriptions.Count.ToString(CultureInfo.InvariantCulture));
		}
		catch (Exception ex)
		{
			LogError("PROFILE_MAPPING load failed: " + RealExceptionMessage(ex));
		}
	}

	private static void LoadCustomNpcInfoDescriptions()
	{
		string root = FindWorkshopContentDir(FindGameRoot());
		if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
		{
			return;
		}
		try
		{
			foreach (string dir in Directory.GetDirectories(root))
			{
				string path = Path.Combine(dir, "Info.json");
				if (!File.Exists(path))
				{
					continue;
				}
				string text = File.ReadAllText(path, Encoding.UTF8);
				if (text.IndexOf("NpcInfo", StringComparison.OrdinalIgnoreCase) < 0)
				{
					continue;
				}
				LoadCustomNpcInfoBlocks(ExtractJsonRawString(text, "Desc"));
			}
		}
		catch (Exception ex)
		{
			LogError("LoadCustomNpcInfoDescriptions failed: " + RealExceptionMessage(ex));
		}
	}

	private static void LoadCustomNpcInfoBlocks(string text)
	{
		if (string.IsNullOrEmpty(text) || text.IndexOf("NpcInfo", StringComparison.OrdinalIgnoreCase) < 0)
		{
			return;
		}
		foreach (Match match in Regex.Matches(text, "<NpcInfo\\b(?<attrs>[^>]*)>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
		{
			string attrs = match.Groups["attrs"].Value;
			string name = ExtractAttributeValue(attrs, "Name");
			string desc = ExtractAttributeValue(attrs, "Desc");
			desc = StripRichText(desc ?? "").Trim();
			if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(desc) && desc.Length <= 220)
			{
				AddCustomNpcInfoDescription(name, desc);
			}
		}
	}

	private static string ExtractAttributeValue(string attrs, string name)
	{
		if (string.IsNullOrEmpty(attrs) || string.IsNullOrEmpty(name))
		{
			return "";
		}
		Match match = Regex.Match(attrs, "\\b" + Regex.Escape(name) + "\\s*=\\s*\"(?<value>[^\"]*)\"", RegexOptions.IgnoreCase | RegexOptions.Singleline);
		return match.Success ? match.Groups["value"].Value.Trim() : "";
	}

	private static void AddCustomNpcInfoDescription(string name, string desc)
	{
		name = (name ?? "").Trim();
		desc = (desc ?? "").Trim();
		if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(desc))
		{
			return;
		}
		CustomNpcInfoDescriptions[name] = desc;
		string normalized = NormalizeNpcNameKey(name);
		if (!string.IsNullOrEmpty(normalized))
		{
			CustomNpcInfoDescriptions[normalized] = desc;
		}
	}

	private static string LookupCustomNpcInfoDescription(string npcName)
	{
		if (string.IsNullOrEmpty(npcName))
		{
			return "";
		}
		string desc;
		if (CustomNpcInfoDescriptions.TryGetValue(npcName.Trim(), out desc))
		{
			return desc;
		}
		string normalized = NormalizeNpcNameKey(npcName);
		return !string.IsNullOrEmpty(normalized) && CustomNpcInfoDescriptions.TryGetValue(normalized, out desc) ? desc : "";
	}

	private static string NormalizeNpcNameKey(string name)
	{
		string text = StripRichText(name ?? "").Trim();
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		text = Regex.Replace(text, "\\s+", "");
		text = text.Replace("　", "");
		return text;
	}

	private static string ExtractJsonRawString(string json, string key)
	{
		if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key))
		{
			return "";
		}
		Match match = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"])*)\"", RegexOptions.Singleline);
		if (!match.Success)
		{
			return "";
		}
		return UnescapeJsonString(match.Groups[1].Value);
	}

	private static void LoadOfficialProfiles()
	{
		string path = FindProfileFile("AI官方轮回者身份精炼.md");
		if (string.IsNullOrEmpty(path) || !File.Exists(path))
		{
			return;
		}
		string[] lines = File.ReadAllLines(path, Encoding.UTF8);
		foreach (string raw in lines)
		{
			string line = (raw ?? "").Trim();
			int colon = line.IndexOf('：');
			if (colon <= 0)
			{
				continue;
			}
			string name = line.Substring(0, colon).Trim();
			string profile = line.Substring(colon + 1).Trim();
			if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(profile) && !name.StartsWith("说明", StringComparison.Ordinal))
			{
				OfficialReincarnatorProfiles[name] = profile;
			}
		}
	}

	private static string FindProfileFile(string fileName)
	{
		List<string> paths = new List<string>();
		string modDir = "";
		if (!string.IsNullOrEmpty(configFilePath))
		{
			modDir = Path.GetDirectoryName(configFilePath) ?? "";
		}
		if (!string.IsNullOrEmpty(modDir))
		{
			paths.Add(Path.Combine(Path.Combine(modDir, "Docs"), fileName));
			paths.Add(Path.Combine(modDir, fileName));
		}
		foreach (string path in paths)
		{
			if (!string.IsNullOrEmpty(path) && File.Exists(path))
			{
				return path;
			}
		}
		return "";
	}

	private static List<string> CollectMoodEntryLines(object moodMap, int limit)
	{
		List<string> lines = new List<string>();
		if (!(moodMap is IEnumerable enumerable) || moodMap is string)
		{
			return lines;
		}
		foreach (object item in enumerable)
		{
			if (lines.Count >= limit)
			{
				break;
			}
			object mood = GetDictionaryValue(item);
			if (mood == null)
			{
				continue;
			}
			object def = GetFieldOrProperty(mood, "def");
			string name = FirstNonEmpty(GetDisplayName(def), GetDisplayName(mood), Convert.ToString(GetFieldOrProperty(mood, "Group")));
			string value = FirstNonEmpty(Convert.ToString(GetFieldOrProperty(def, "Value"), CultureInfo.InvariantCulture), Convert.ToString(GetFieldOrProperty(mood, "Value"), CultureInfo.InvariantCulture), Convert.ToString(GetFieldOrProperty(mood, "MoodValue"), CultureInfo.InvariantCulture));
			if (!string.IsNullOrEmpty(name))
			{
				lines.Add(name + " " + value);
			}
		}
		return lines;
	}

	private static MoodSummary CollectSignificantMoodLabels(object npc)
	{
		EnsureProfileMappingsLoaded();
		object moodData = GetFieldOrProperty(GetFieldOrProperty(npc, "PropertyMgr"), "MoodData");
		List<MoodEntry> mapEntries = CollectMoodEntries(GetFieldOrProperty(moodData, "m_mapId2Mood"));
		List<MoodEntry> listEntries = CollectMoodEntriesFromMoodList(GetFieldOrProperty(moodData, "MoodList"));
		List<MoodEntry> entries = listEntries.Count > 0 ? listEntries : mapEntries;
		List<MoodEntry> positive = new List<MoodEntry>();
		List<MoodEntry> negative = new List<MoodEntry>();
		entries = AggregateMoodEntries(entries);
		foreach (MoodEntry entry in entries)
		{
			if (entry == null || string.IsNullOrEmpty(entry.Name))
			{
				continue;
			}
			if (entry.Value >= 10f)
			{
				positive.Add(entry);
			}
			else if (entry.Value <= -10f)
			{
				negative.Add(entry);
			}
		}
		positive.Sort((a, b) => b.Value.CompareTo(a.Value));
		negative.Sort((a, b) => a.Value.CompareTo(b.Value));
		List<string> positiveNames = new List<string>();
		List<string> negativeNames = new List<string>();
		for (int i = 0; i < positive.Count && positiveNames.Count < 3; i++)
		{
			AddUniqueMoodText(positiveNames, FormatMoodForPrompt(positive[i]));
		}
		for (int i = 0; i < negative.Count && negativeNames.Count < 3; i++)
		{
			AddUniqueMoodText(negativeNames, FormatMoodForPrompt(negative[i]));
		}
		return new MoodSummary
		{
			Positive = positiveNames.Count > 0 ? string.Join("\n", positiveNames.ToArray()) : "",
			Negative = negativeNames.Count > 0 ? string.Join("\n", negativeNames.ToArray()) : ""
		};
	}

	private static void AddUniqueMoodText(List<string> list, string text)
	{
		if (list == null || string.IsNullOrEmpty(text) || list.Contains(text))
		{
			return;
		}
		list.Add(text);
	}

	private static List<MoodEntry> AggregateMoodEntries(List<MoodEntry> entries)
	{
		List<MoodEntry> result = new List<MoodEntry>();
		if (entries == null || entries.Count == 0)
		{
			return result;
		}
		Dictionary<string, MoodEntry> map = new Dictionary<string, MoodEntry>();
		foreach (MoodEntry entry in entries)
		{
			if (entry == null || string.IsNullOrEmpty(entry.Name))
			{
				continue;
			}
			string key = MoodEntryKey(entry);
			if (string.IsNullOrEmpty(key))
			{
				key = entry.Name;
			}
			MoodEntry aggregate;
			if (!map.TryGetValue(key, out aggregate))
			{
				aggregate = new MoodEntry { Id = entry.Id, Name = entry.Name, Text = entry.Text, Value = entry.Value, Count = Math.Max(1, entry.Count) };
				map[key] = aggregate;
				result.Add(aggregate);
			}
			else
			{
				aggregate.Value += entry.Value;
				aggregate.Count += Math.Max(1, entry.Count);
			}
		}
		return result;
	}

	private static string MoodEntryKey(MoodEntry entry)
	{
		if (entry == null)
		{
			return "";
		}
		return FirstNonEmpty(entry.Id, entry.Name);
	}

	private static List<MoodEntry> CollectMoodEntries(object moodMap)
	{
		List<MoodEntry> entries = new List<MoodEntry>();
		if (!(moodMap is IEnumerable enumerable) || moodMap is string)
		{
			return entries;
		}
		foreach (object item in enumerable)
		{
			object mood = GetDictionaryValue(item);
			if (mood == null)
			{
				continue;
			}
			object def = GetFieldOrProperty(mood, "def");
			string id = FirstNonEmpty(Convert.ToString(GetFieldOrProperty(def, "Name")), Convert.ToString(GetFieldOrProperty(def, "DefName")), Convert.ToString(GetFieldOrProperty(mood, "Name")), Convert.ToString(GetFieldOrProperty(mood, "DefName")), Convert.ToString(GetFieldOrProperty(mood, "Group")));
			string name = FirstNonEmpty(GetDisplayName(def), GetDisplayName(mood), Convert.ToString(GetFieldOrProperty(mood, "Group")));
			string text = GetMoodDescriptionText(mood, def);
			string valueText = FirstNonEmpty(Convert.ToString(GetFieldOrProperty(def, "Value"), CultureInfo.InvariantCulture), Convert.ToString(GetFieldOrProperty(mood, "Value"), CultureInfo.InvariantCulture), Convert.ToString(GetFieldOrProperty(mood, "MoodValue"), CultureInfo.InvariantCulture));
			if (!string.IsNullOrEmpty(name) && float.TryParse(valueText, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
			{
				entries.Add(new MoodEntry { Id = id, Name = name, Text = text, Value = value, Count = 1 });
			}
		}
		return entries;
	}

	private static List<MoodEntry> CollectMoodEntriesFromMoodList(object moodList)
	{
		List<MoodEntry> entries = new List<MoodEntry>();
		if (!(moodList is IEnumerable enumerable) || moodList is string)
		{
			return entries;
		}
		foreach (object item in enumerable)
		{
			if (!(GetDictionaryValue(item) is IEnumerable enumerable2))
			{
				continue;
			}
			foreach (object mood in enumerable2)
			{
				object def = GetFieldOrProperty(mood, "def");
				string id = FirstNonEmpty(Convert.ToString(GetFieldOrProperty(def, "Name")), Convert.ToString(GetFieldOrProperty(def, "DefName")), Convert.ToString(GetFieldOrProperty(mood, "Name")), Convert.ToString(GetFieldOrProperty(mood, "DefName")), Convert.ToString(GetFieldOrProperty(mood, "Group")));
				string name = FirstNonEmpty(GetDisplayName(def), GetDisplayName(mood), Convert.ToString(GetFieldOrProperty(mood, "Group")));
				string text = GetMoodDescriptionText(mood, def);
				string valueText = FirstNonEmpty(Convert.ToString(GetFieldOrProperty(def, "Value"), CultureInfo.InvariantCulture), Convert.ToString(GetFieldOrProperty(mood, "Value"), CultureInfo.InvariantCulture), Convert.ToString(GetFieldOrProperty(mood, "MoodValue"), CultureInfo.InvariantCulture));
				if (!string.IsNullOrEmpty(name) && float.TryParse(valueText, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
				{
					entries.Add(new MoodEntry { Id = id, Name = name, Text = text, Value = value, Count = 1 });
				}
			}
		}
		return entries;
	}

	private static string GetMoodDescriptionText(object mood, object def)
	{
		string extra = NormalizeInlineText(Convert.ToString(GetFieldOrProperty(mood, "ExDesc")));
		string text = FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(def, "Desc")),
			Convert.ToString(GetFieldOrProperty(mood, "Desc")));
		if (!string.IsNullOrEmpty(extra) && !string.IsNullOrEmpty(text))
		{
			text = text.Replace("[TXT]", extra).Replace("[IT]", extra).Replace("[HE]", extra).Replace("[HENAME]", extra);
		}
		text = NormalizeInlineText(text);
		if (text == "Desc." || text == "Desc")
		{
			return "";
		}
		return text;
	}

	private static string FormatMoodForPrompt(MoodEntry entry)
	{
		if (entry == null)
		{
			return "";
		}
		return FirstNonEmpty(entry.Text, entry.Name);
	}

	private static string CollectRecentGameMemories(object npc)
	{
		if (memoryReferenceCount <= 0)
		{
			return "none";
		}
		object obj = FirstNonNull(GetFieldOrProperty(npc, "MemeryList"), GetFieldOrProperty(npc, "MemeriesList"), GetFieldOrProperty(npc, "MemoryList"), GetFieldOrProperty(npc, "MemoriesList"));
		if (!(obj is IEnumerable enumerable))
		{
			return "none";
		}
		List<string> list = new List<string>();
		foreach (object item in enumerable)
		{
			object dictionaryValue = GetDictionaryValue(item);
			string text = FirstNonEmpty(Convert.ToString(GetFieldOrProperty(dictionaryValue, "Txt")), Convert.ToString(GetFieldOrProperty(dictionaryValue, "Text")), Convert.ToString(GetFieldOrProperty(dictionaryValue, "Content")), Convert.ToString(GetFieldOrProperty(dictionaryValue, "Name")));
			text = StripRichText(text).Trim();
			if (!string.IsNullOrEmpty(text) && !text.StartsWith("[AI", StringComparison.Ordinal))
			{
				string text2 = FirstNonEmpty(Convert.ToString(GetFieldOrProperty(dictionaryValue, "TimeDesc")), Convert.ToString(GetFieldOrProperty(dictionaryValue, "TimeText")), Convert.ToString(GetFieldOrProperty(dictionaryValue, "Time")));
				text2 = StripRichText(text2).Trim();
				list.Add(string.IsNullOrEmpty(text2) ? text : (text2 + ":" + text));
			}
		}
		if (list.Count == 0)
		{
			return "none";
		}
		int num = Math.Max(0, list.Count - memoryReferenceCount);
		List<string> list2 = new List<string>();
		for (int i = num; i < list.Count; i++)
		{
			list2.Add(list[i]);
		}
		return string.Join(" | ", list2.ToArray());
	}

	private static string CollectRecentGameMemoriesForPartner(object npc, string partnerName)
	{
		if (memoryReferenceCount <= 0)
		{
			return "none";
		}
		if (string.IsNullOrEmpty(partnerName))
		{
			return "none";
		}
		object obj = FirstNonNull(GetFieldOrProperty(npc, "MemeryList"), GetFieldOrProperty(npc, "MemeriesList"), GetFieldOrProperty(npc, "MemoryList"), GetFieldOrProperty(npc, "MemoriesList"));
		if (!(obj is IEnumerable enumerable))
		{
			return "none";
		}
		string text = "对" + partnerName + "：";
		string text2 = "对" + partnerName + ":";
		string text3 = "关于" + partnerName + "：";
		string text4 = "关于" + partnerName + ":";
		string text5 = "和" + partnerName;
		string text6 = "与" + partnerName;
		List<string> list = new List<string>();
		foreach (object item in enumerable)
		{
			object dictionaryValue = GetDictionaryValue(item);
			string memoryText = FirstNonEmpty(Convert.ToString(GetFieldOrProperty(dictionaryValue, "Txt")), Convert.ToString(GetFieldOrProperty(dictionaryValue, "Text")), Convert.ToString(GetFieldOrProperty(dictionaryValue, "Content")), Convert.ToString(GetFieldOrProperty(dictionaryValue, "Name")));
			memoryText = StripRichText(memoryText).Trim();
			if (!string.IsNullOrEmpty(memoryText) && !memoryText.StartsWith("[AI", StringComparison.Ordinal))
			{
				if (memoryText.StartsWith(text, StringComparison.Ordinal))
				{
					list.Add(memoryText.Substring(text.Length).Trim());
				}
				else if (memoryText.StartsWith(text2, StringComparison.Ordinal))
				{
					list.Add(memoryText.Substring(text2.Length).Trim());
				}
				else if (memoryText.StartsWith(text3, StringComparison.Ordinal))
				{
					list.Add(memoryText.Substring(text3.Length).Trim());
				}
				else if (memoryText.StartsWith(text4, StringComparison.Ordinal))
				{
					list.Add(memoryText.Substring(text4.Length).Trim());
				}
				else if (memoryText.IndexOf(partnerName, StringComparison.Ordinal) >= 0 && (memoryText.StartsWith(text5, StringComparison.Ordinal) || memoryText.StartsWith(text6, StringComparison.Ordinal)))
				{
					list.Add(memoryText);
				}
			}
		}
		if (list.Count == 0)
		{
			return "none";
		}
		int num = Math.Max(0, list.Count - memoryReferenceCount);
		List<string> list2 = new List<string>();
		for (int i = num; i < list.Count; i++)
		{
			if (!string.IsNullOrEmpty(list[i]))
			{
				list2.Add(list[i]);
			}
		}
		if (list2.Count != 0)
		{
			return string.Join(" | ", list2.ToArray());
		}
		return "none";
	}

	private static string CollectWorldContext()
	{
		object worldInstance = GetWorldInstance();
		List<string> list = new List<string>();
		object fieldOrProperty = GetFieldOrProperty(worldInstance, "Weather");
		AddPart(list, "season", Invoke(fieldOrProperty, "GetSeason"));
		AddPart(list, "dayCount", GetFieldOrProperty(worldInstance, "DayCount"));
		if (list.Count != 0)
		{
			return string.Join("; ", list.ToArray());
		}
		return "none";
	}

	private static double GetGameClockSeconds()
	{
		object worldInstance = GetWorldInstance();
		if (worldInstance == null)
		{
			return Time.time;
		}
		double num = ReadDouble(FirstNonNull(GetFieldOrProperty(worldInstance, "DayCount"), GetFieldOrProperty(worldInstance, "dayCount")));
		double num2 = ReadDouble(FirstNonNull(GetFieldOrProperty(worldInstance, "DaySecond"), GetFieldOrProperty(worldInstance, "daySecond")));
		double num3 = ReadDouble(FirstNonNull(GetFieldOrProperty(worldInstance, "DayHour"), GetFieldOrProperty(worldInstance, "dayHour")));
		if (num != 0.0 || num2 != 0.0)
		{
			return num * 86400.0 + num2;
		}
		if (num3 != 0.0)
		{
			return num * 86400.0 + num3 * 3600.0;
		}
		return Time.time;
	}

	private static double ReadDouble(object value)
	{
		if (value == null)
		{
			return 0.0;
		}
		try
		{
			return Convert.ToDouble(value, CultureInfo.InvariantCulture);
		}
		catch
		{
			return 0.0;
		}
	}

	private static string SummarizeFeatureCategories(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		string[] array = text.Split(new string[1] { " | " }, StringSplitOptions.RemoveEmptyEntries);
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		List<string> list3 = new List<string>();
		List<string> list4 = new List<string>();
		List<string> list5 = new List<string>();
		string[] array2 = array;
		foreach (string text2 in array2)
		{
			string value = text2.Trim();
			AddFeatureCategory(value, list, 3, "悲观", "乐观", "麻木", "敏感", "热情", "冷漠", "坚强", "柔弱", "心浮气躁", "心如止水", "粗心", "细心", "懒惰", "勤快", "亲和", "残酷", "心结", "消沉", "凶猛", "温顺和善", "好奇", "懒惰调皮", "洁癖", "邋遢", "仗义", "鲁莽", "胆小", "悠闲", "侠义豪爽", "狡猾", "执着", "不善交际", "残忍冷静", "胸有大志", "完美主义");
			AddFeatureCategory(value, list2, 2, "娇生惯养", "养尊处优", "读书人", "手艺人", "艺术家", "战士", "剑痴", "神厨", "医者仁心");
			AddFeatureCategory(value, list3, 2, "面相丑陋", "丑陋至极", "容貌俊美", "惊世美貌", "高大", "矮小", "优雅", "受欢迎");
			AddFeatureCategory(value, list4, 2, "笨手笨脚", "经脉残缺", "身体透支", "身体衰竭", "保养良好", "恢复力", "耐寒", "耐热", "哑巴", "步履如飞", "消化不良", "铁胃", "视力好", "畏火", "迅捷", "警觉", "轻巧", "长寿", "龟速");
			AddFeatureCategory(value, list5, 2, "慧根", "药性精通", "明察秋毫", "灵性", "天赋异禀");
		}
		List<string> list6 = new List<string>();
		AddFeatureSummary(list6, "性情", list);
		AddFeatureSummary(list6, "出身/志业", list2);
		AddFeatureSummary(list6, "外貌/气质", list3);
		AddFeatureSummary(list6, "体质/健康", list4);
		AddFeatureSummary(list6, "天赋", list5);
		return string.Join("；", list6.ToArray());
	}

	private static void AddFeatureCategory(string value, List<string> target, int maxCount, params string[] names)
	{
		if (target.Count >= maxCount || string.IsNullOrEmpty(value))
		{
			return;
		}
		for (int i = 0; i < names.Length; i++)
		{
			if (value == names[i] && !target.Contains(value))
			{
				target.Add(value);
				break;
			}
		}
	}

	private static void AddFeatureSummary(List<string> summaries, string label, List<string> values)
	{
		if (values.Count > 0)
		{
			summaries.Add(label + ":" + string.Join("、", values.ToArray()));
		}
	}

	private static bool IsVisibleInBubbleMode(DebugEntry entry)
	{
		if (entry == null)
		{
			return false;
		}
		if (entry.Messages.Count > 0)
		{
			return true;
		}
		return !string.IsNullOrEmpty(entry.FinalText) && (ShouldShowSystemNoticeInBubbleMode(entry.Status, entry.FinalText) || ShouldShowAsBubbleMessage(entry.Status));
	}

	private static int AddDebug(string title, string prompt, string aiOutput, string finalText, string status)
	{
		lock (DebugLock)
		{
			string storedPrompt = showFullPrompt ? (prompt ?? "") : "";
			DebugEntry debugEntry = new DebugEntry();
			debugEntry.Id = ++debugSequence;
			debugEntry.Time = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
			debugEntry.Title = title;
			debugEntry.Prompt = storedPrompt;
			debugEntry.AiOutput = showFullPrompt ? (aiOutput ?? "") : "";
			debugEntry.FinalText = finalText ?? "";
			debugEntry.Status = status ?? "";
			DebugEntry debugEntry2 = debugEntry;
			DebugEntries.Add(debugEntry2);
			bool trimmed = TrimDebugEntriesLocked();
			if (DebugModeSetting || trimmed || IsVisibleInBubbleMode(debugEntry2))
			{
				debugEntriesVersion++;
			}
			return debugEntry2.Id;
		}
	}

	private static void TrimDebugEntries()
	{
		lock (DebugLock)
		{
			TrimDebugEntriesLocked();
		}
	}

	private static bool TrimDebugEntriesLocked()
	{
		int removeCount = DebugEntries.Count - maxChatRounds;
		if (removeCount > 0)
		{
			DebugEntries.RemoveRange(0, removeCount);
			return true;
		}
		return false;
	}

	private static void UpdateDebug(int id, string aiOutput, string finalText, string status)
	{
		lock (DebugLock)
		{
			foreach (DebugEntry debugEntry in DebugEntries)
			{
				if (debugEntry.Id == id)
				{
					bool wasVisible = IsVisibleInBubbleMode(debugEntry);
					if (!string.IsNullOrEmpty(aiOutput))
					{
						debugEntry.AiOutput = showFullPrompt ? aiOutput : "";
					}
					if (!string.IsNullOrEmpty(finalText))
					{
						debugEntry.FinalText = finalText;
						if (ShouldShowAsBubbleMessage(status))
						{
							debugEntry.Messages.Add(finalText);
						}
					}
					if (!string.IsNullOrEmpty(status))
					{
						debugEntry.Status = status;
					}
					if (DebugModeSetting || wasVisible || IsVisibleInBubbleMode(debugEntry))
					{
						debugEntriesVersion++;
					}
					break;
				}
			}
		}
	}

	private static void UpdateDebugPromptAndStatus(int id, string prompt, string status)
	{
		lock (DebugLock)
		{
			foreach (DebugEntry debugEntry in DebugEntries)
			{
				if (debugEntry.Id == id)
				{
					if (prompt != null && showFullPrompt)
					{
						debugEntry.Prompt = prompt;
					}
					if (!string.IsNullOrEmpty(status))
					{
						debugEntry.Status = status;
					}
					if (DebugModeSetting)
					{
						debugEntriesVersion++;
					}
					break;
				}
			}
		}
	}

	private static void EnsureDebugWindow()
	{
		if (!gameSessionActive || !showDebugWindow)
		{
			return;
		}
		if (GRoot.inst == null)
		{
			debugWindowCreated = false;
			fairyWindow = null;
			return;
		}
		if (fairyWindow != null && !fairyWindow.IsAttachedToRoot())
		{
			fairyWindow = null;
			debugWindowCreated = false;
			Log("DEBUG_WINDOW detached; recreating");
		}
		if (!debugWindowCreated || fairyWindow == null)
		{
			fairyWindow = new AICharacterMemoryDialogueFairyWindow();
			fairyWindow.Show();
			debugWindowCreated = true;
		}
	}

	private static void CheckDebugWindowRecovery()
	{
		float now = Time.realtimeSinceStartup;
		if (now < nextWindowRecoverCheckRealtime)
		{
			return;
		}
		nextWindowRecoverCheckRealtime = now + WindowRecoverCheckInterval;
		EnsureDebugWindow();
	}

	private static void ActivateGameSession(string source, int mapSignature)
	{
		if (!gameSessionActive)
		{
			gameSessionActive = true;
			activeMapSignature = mapSignature;
			ResetRuntimeSessionState(source);
			worldReadyRealtime = Time.realtimeSinceStartup + WorldStabilizeDelaySeconds;
			nextWindowRecoverCheckRealtime = 0f;
			Log("GAME_SESSION active; source=" + SafeLine(source) + "; signature=" + mapSignature.ToString(CultureInfo.InvariantCulture) + "; stableAfter=" + WorldStabilizeDelaySeconds.ToString("0.###", CultureInfo.InvariantCulture));
		}
		CheckDebugWindowRecovery();
	}

	private static void CloseDebugWindow(string reason)
	{
		try
		{
			if (fairyWindow != null)
			{
				fairyWindow.Hide();
				fairyWindow.Dispose();
			}
		}
		catch (Exception ex)
		{
			LogError("CloseDebugWindow failed: " + RealExceptionMessage(ex));
		}
		fairyWindow = null;
		debugWindowCreated = false;
		nextWindowRecoverCheckRealtime = 0f;
		Log("DEBUG_WINDOW closed; reason=" + SafeLine(reason));
	}

	private static void ResetRuntimeSessionState(string reason)
	{
		runtimeSessionGeneration++;
		lock (PendingLock)
		{
			PendingWrites.Clear();
			PendingDialogueLines.Clear();
			dialogueInProgress = false;
			dialogueLockedUntil = 0f;
		}
		lock (PromptCaptureLock)
		{
			PendingPromptCaptures.Clear();
		}
		lock (PendingCommandEventLock)
		{
			PendingCommandEventsWhilePaused.Clear();
		}
		dialoguePlayClock = 0f;
		lastPlaybackCheckTime = 0f;
		lastPlaybackGameClock = -1.0;
		dialoguePlaybackCanProcessFrame = false;
		aiCooldownUntilPlayClock = 0f;
		nextDailyTriggerPlayClock = 0f;
		dialogueCandidateCacheUntilRealtime = 0f;
		DialogueCandidateCache.Clear();
		NpcReferenceStatusCache.Clear();
		NpcPairStatusCache.Clear();
		IdentityProfileCache.Clear();
		RelationshipSummaryCache.Clear();
		ReadableEventContextCache.Clear();
		lock (PerfTraceLock)
		{
			RecentPerfTraceLines.Clear();
		}
		nextPerfRecentDumpRealtime = 0f;
		worldReadyRealtime = 0f;
		ActiveCommandEventCooldowns.Clear();
		debugEntriesVersion++;
		Log("RUNTIME_SESSION reset; reason=" + SafeLine(reason) + "; generation=" + runtimeSessionGeneration.ToString(CultureInfo.InvariantCulture));
	}

	private static List<DialogueCandidate> GetDialogueCandidates()
	{
		return GetDialogueCandidates(0);
	}

	private static List<DialogueCandidate> GetDialogueCandidates(int traceId)
	{
		float now = Time.realtimeSinceStartup;
		if (dialogueCandidateCacheUntilRealtime > now)
		{
			return DialogueCandidateCache;
		}
		float rebuildStart = PerfTraceNow();
		DialogueCandidateCache.Clear();
		object enumerableObj = GetNpcEnumerable(preferActive: true);
		if (!(enumerableObj is IEnumerable enumerable) || enumerableObj is string)
		{
			dialogueCandidateCacheUntilRealtime = now + 0.5f;
			RecordPerfTrace(traceId, "select", "RebuildDialogueCandidates", rebuildStart, 8f, "status=no-enumerable; candidates=0");
			return DialogueCandidateCache;
		}
		int scanned = 0;
		foreach (object npc in enumerable)
		{
			scanned++;
			if (npc == null || !CanDialogueWithNpc(npc))
			{
				continue;
			}
			DialogueCandidateCache.Add(new DialogueCandidate
			{
				Npc = npc,
				Name = GetNpcName(npc),
				Key = GetNpcKey(npc),
				Context = null
			});
		}
		dialogueCandidateCacheUntilRealtime = now + DialogueCandidateCacheSeconds;
		RecordPerfTrace(traceId, "select", "RebuildDialogueCandidates", rebuildStart, 8f, "scanned=" + scanned.ToString(CultureInfo.InvariantCulture) + "; candidates=" + DialogueCandidateCache.Count.ToString(CultureInfo.InvariantCulture));
		return DialogueCandidateCache;
	}

	private static bool ShouldShowAsBubbleMessage(string status)
	{
		string text = status ?? "";
		return text.IndexOf("气泡", StringComparison.Ordinal) >= 0 || text.IndexOf("自言自语", StringComparison.Ordinal) >= 0 || text.IndexOf("事件发言", StringComparison.Ordinal) >= 0;
	}

	private static void RefreshFairyWindow()
	{
		if (fairyWindow != null)
		{
			fairyWindow.RefreshRecords();
		}
	}

	private static void InitPaths()
	{
		string path = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".";
		configFilePath = Path.Combine(path, "AICharacterMemoryDialogue.config.json");
	}

	private static void LoadConfig()
	{
		try
		{
			EnsureDefaultConfigFile();
			if (!string.IsNullOrEmpty(configFilePath) && File.Exists(configFilePath))
			{
				string text = File.ReadAllText(configFilePath, Encoding.UTF8);
				showDebugWindow = ReadConfigBool(text, "ShowDebugWindow", fallback: true);
				showFullPrompt = ReadConfigBool(text, "ShowFullPrompt", fallback: false);
				showRawAiOutput = ReadConfigBool(text, "ShowRawAiOutput", fallback: false);
				showSummaryBubble = ReadConfigBool(text, "ShowSummaryBubble", fallback: true);
				activeProvider = NormalizeProvider(ReadConfigString(text, "ActiveProvider", "DeepSeek"));
				deepSeekModel = NormalizeDeepSeekModel(ReadProviderString(text, "DeepSeek", "Model", ReadConfigString(text, "DeepSeekModel", "deepseek-v4-flash")));
				deepSeekApiKey = ReadProviderString(text, "DeepSeek", "ApiKey", ReadConfigString(text, "DeepSeekApiKey", ""));
				mimoPlanModel = NormalizeMimoModel(ReadProviderString(text, "MIMO_PLAN", "Model", "mimo-v2.5"));
				mimoPlanApiKey = ReadProviderString(text, "MIMO_PLAN", "ApiKey", "");
				mimoPlanBaseUrl = NormalizeBaseUrl(ReadProviderString(text, "MIMO_PLAN", "BaseUrl", "https://token-plan-cn.xiaomimimo.com/v1"), "https://token-plan-cn.xiaomimimo.com/v1");
				mimoTokenModel = NormalizeMimoModel(ReadProviderString(text, "MIMO_TOKEN", "Model", "mimo-v2.5"));
				mimoTokenApiKey = ReadProviderString(text, "MIMO_TOKEN", "ApiKey", "");
				userPromptPrefix = ReadConfigString(text, "UserPromptPrefix", "");
				fontSize = ClampInt(ReadConfigInt(text, "FontSize", 36), 14, 80);
				WindowWidthSetting = ReadConfigFloat(text, "WindowWidth", 1180f);
				WindowHeightSetting = ReadConfigFloat(text, "WindowHeight", 820f);
				windowFrameAlpha = ClampWindowFrameAlpha(ReadConfigFloat(text, "WindowFrameAlpha", DefaultWindowFrameAlpha));
				maxChatRounds = ClampInt(ReadConfigInt(text, "MaxChatRounds", ReadConfigInt(text, "MaxDebugEntries", DefaultMaxChatRounds)), 1, 50);
				DebugChatRoundGapSetting = ReadConfigInt(text, "DebugChatRoundGap", 10);
				apiTimeoutMs = ClampInt(ReadConfigInt(text, "ApiTimeoutMs", 30000), 3000, 120000);
				dialogueChancePercent = ClampInt(ReadConfigInt(text, "DialogueChancePercent", 70), 0, 100);
				memoryReferenceChancePercent = ClampInt(ReadConfigInt(text, "MemoryReferenceChancePercent", 30), 0, 100);
				monologueWeight = ClampInt(ReadConfigInt(text, "MonologueWeight", 30), 0, 100);
				companionTalkWeight = 100 - monologueWeight;
				enemyTalkWeight = ClampInt(ReadConfigInt(text, "EnemyTalkWeight", 35), 0, 999);
				memoryReferenceCount = ClampInt(ReadConfigInt(text, "MemoryReferenceCount", DefaultMemoryReferenceCount), 0, 10);
				minDialogueRounds = ClampInt(ReadConfigInt(text, "MinDialogueRounds", DefaultMinDialogueRounds), 1, 8);
				maxDialogueRounds = ClampInt(ReadConfigInt(text, "MaxDialogueRounds", DefaultMaxDialogueRounds), 1, 8);
				if (maxDialogueRounds < minDialogueRounds)
				{
					maxDialogueRounds = minDialogueRounds;
				}
				minDialogueWords = ClampInt(ReadConfigInt(text, "MinDialogueWords", DefaultMinDialogueWords), 5, 120);
				maxDialogueWords = ClampInt(ReadConfigInt(text, "MaxDialogueWords", DefaultMaxDialogueWords), 5, 120);
				if (maxDialogueWords < minDialogueWords)
				{
					maxDialogueWords = minDialogueWords;
				}
				minSummaryWords = ClampInt(ReadConfigInt(text, "MinSummaryWords", DefaultMinSummaryWords), 10, 160);
				maxSummaryWords = ClampInt(ReadConfigInt(text, "MaxSummaryWords", DefaultMaxSummaryWords), 10, 160);
				if (maxSummaryWords < minSummaryWords)
				{
					maxSummaryWords = minSummaryWords;
				}
				commandEventWords = ClampInt(ReadConfigInt(text, "CommandEventWords", DefaultCommandEventWords), 5, 80);
				nearbyRadius = ClampInt(ReadConfigInt(text, "NearbyRadius", 8), 0, 50);
				BubbleDisplaySecondsSetting = ReadConfigFloat(text, "BubbleDisplaySeconds", DefaultBubbleDisplaySeconds);
				ReplyBubbleGapSecondsSetting = ReadConfigFloat(text, "ReplyBubbleGapSeconds", DefaultReplyBubbleGapSeconds);
				DialogueLineIntervalSetting = ReadConfigFloat(text, "DialogueLineIntervalSeconds", 5f);
				summaryWriteGapSeconds = Math.Max(0f, ReadConfigFloat(text, "SummaryWriteGapSeconds", 0.5f));
				AiTriggerCooldownSecondsSetting = ReadConfigFloat(text, "AiTriggerCooldownSeconds", 1f);
				TrimDebugEntries();
				Log("CONFIG loaded; memoryChance=" + memoryReferenceChancePercent.ToString(CultureInfo.InvariantCulture) + "; nearbyRadius=" + nearbyRadius.ToString(CultureInfo.InvariantCulture) + "; lineInterval=" + dialogueLineInterval.ToString("0.###", CultureInfo.InvariantCulture) + "; cooldown=" + aiTriggerCooldownSeconds.ToString("0.###", CultureInfo.InvariantCulture) + "; window=" + showDebugWindow);
			}
		}
		catch (Exception ex)
		{
			LogError("LoadConfig failed: " + RealExceptionMessage(ex));
		}
	}

	private static void EnsureDefaultConfigFile()
	{
		if (!string.IsNullOrEmpty(configFilePath) && !File.Exists(configFilePath))
		{
			string contents = "{\n  \"ShowDebugWindow\": true,\n  \"ShowFullPrompt\": false,\n  \"ShowRawAiOutput\": false,\n  \"ShowSummaryBubble\": true,\n  \"FontSize\": 36,\n  \"WindowWidth\": 1180,\n  \"WindowHeight\": 820,\n  \"WindowFrameAlpha\": 0.70,\n  \"MaxChatRounds\": 10,\n  \"DebugChatRoundGap\": 10,\n  \"ActiveProvider\": \"DeepSeek\",\n  \"Providers\": {\n    \"DeepSeek\": {\n      \"ApiKey\": \"\",\n      \"Model\": \"deepseek-v4-flash\"\n    },\n    \"MIMO_PLAN\": {\n      \"ApiKey\": \"\",\n      \"Model\": \"mimo-v2.5\",\n      \"BaseUrl\": \"https://token-plan-cn.xiaomimimo.com/v1\"\n    },\n    \"MIMO_TOKEN\": {\n      \"ApiKey\": \"\",\n      \"Model\": \"mimo-v2.5\"\n    }\n  },\n  \"ApiTimeoutMs\": 30000,\n  \"UserPromptPrefix\": \"\",\n  \"MemoryReferenceChancePercent\": 30,\n  \"MonologueWeight\": 30,\n  \"CompanionTalkWeight\": 70,\n  \"MemoryReferenceCount\": 3,\n  \"MinDialogueRounds\": 2,\n  \"MaxDialogueRounds\": 2,\n  \"MinDialogueWords\": 20,\n  \"MaxDialogueWords\": 45,\n  \"MinSummaryWords\": 40,\n  \"MaxSummaryWords\": 70,\n  \"CommandEventWords\": 20,\n  \"NearbyRadius\": 8,\n  \"BubbleDisplaySeconds\": 4.0,\n  \"ReplyBubbleGapSeconds\": 1.0,\n  \"DialogueLineIntervalSeconds\": 5.0,\n  \"SummaryWriteGapSeconds\": 0.5,\n  \"AiTriggerCooldownSeconds\": 1.0\n}\n";
			File.WriteAllText(configFilePath, contents, Encoding.UTF8);
		}
	}

	public static void SaveConfigToFile()
	{
		try
		{
			if (string.IsNullOrEmpty(configFilePath))
			{
				InitPaths();
			}
			string contents = "{\n  \"ShowDebugWindow\": " + JsonBool(showDebugWindow) + ",\n  \"ShowFullPrompt\": " + JsonBool(showFullPrompt) + ",\n  \"ShowRawAiOutput\": " + JsonBool(showRawAiOutput) + ",\n  \"ShowSummaryBubble\": " + JsonBool(showSummaryBubble) + ",\n  \"FontSize\": " + fontSize.ToString(CultureInfo.InvariantCulture) + ",\n  \"WindowWidth\": " + windowWidth.ToString("0.###", CultureInfo.InvariantCulture) + ",\n  \"WindowHeight\": " + windowHeight.ToString("0.###", CultureInfo.InvariantCulture) + ",\n  \"WindowFrameAlpha\": " + windowFrameAlpha.ToString("0.###", CultureInfo.InvariantCulture) + ",\n  \"MaxChatRounds\": " + maxChatRounds.ToString(CultureInfo.InvariantCulture) + ",\n  \"DebugChatRoundGap\": " + debugChatRoundGap.ToString(CultureInfo.InvariantCulture) + ",\n  \"ActiveProvider\": \"" + EscapeJsonString(activeProvider) + "\",\n  \"Providers\": {\n    \"DeepSeek\": {\n      \"ApiKey\": \"" + EscapeJsonString(deepSeekApiKey) + "\",\n      \"Model\": \"" + EscapeJsonString(deepSeekModel) + "\"\n    },\n    \"MIMO_PLAN\": {\n      \"ApiKey\": \"" + EscapeJsonString(mimoPlanApiKey) + "\",\n      \"Model\": \"" + EscapeJsonString(mimoPlanModel) + "\",\n      \"BaseUrl\": \"" + EscapeJsonString(mimoPlanBaseUrl) + "\"\n    },\n    \"MIMO_TOKEN\": {\n      \"ApiKey\": \"" + EscapeJsonString(mimoTokenApiKey) + "\",\n      \"Model\": \"" + EscapeJsonString(mimoTokenModel) + "\"\n    }\n  },\n  \"ApiTimeoutMs\": " + apiTimeoutMs.ToString(CultureInfo.InvariantCulture) + ",\n  \"UserPromptPrefix\": \"" + EscapeJsonString(userPromptPrefix) + "\",\n  \"MemoryReferenceChancePercent\": " + memoryReferenceChancePercent.ToString(CultureInfo.InvariantCulture) + ",\n  \"MonologueWeight\": " + monologueWeight.ToString(CultureInfo.InvariantCulture) + ",\n  \"CompanionTalkWeight\": " + companionTalkWeight.ToString(CultureInfo.InvariantCulture) + ",\n  \"MemoryReferenceCount\": " + memoryReferenceCount.ToString(CultureInfo.InvariantCulture) + ",\n  \"MinDialogueRounds\": " + minDialogueRounds.ToString(CultureInfo.InvariantCulture) + ",\n  \"MaxDialogueRounds\": " + maxDialogueRounds.ToString(CultureInfo.InvariantCulture) + ",\n  \"MinDialogueWords\": " + minDialogueWords.ToString(CultureInfo.InvariantCulture) + ",\n  \"MaxDialogueWords\": " + maxDialogueWords.ToString(CultureInfo.InvariantCulture) + ",\n  \"MinSummaryWords\": " + minSummaryWords.ToString(CultureInfo.InvariantCulture) + ",\n  \"MaxSummaryWords\": " + maxSummaryWords.ToString(CultureInfo.InvariantCulture) + ",\n  \"CommandEventWords\": " + commandEventWords.ToString(CultureInfo.InvariantCulture) + ",\n  \"NearbyRadius\": " + nearbyRadius.ToString(CultureInfo.InvariantCulture) + ",\n  \"BubbleDisplaySeconds\": " + bubbleDisplaySeconds.ToString("0.###", CultureInfo.InvariantCulture) + ",\n  \"ReplyBubbleGapSeconds\": " + replyBubbleGapSeconds.ToString("0.###", CultureInfo.InvariantCulture) + ",\n  \"DialogueLineIntervalSeconds\": " + dialogueLineInterval.ToString("0.###", CultureInfo.InvariantCulture) + ",\n  \"SummaryWriteGapSeconds\": " + summaryWriteGapSeconds.ToString("0.###", CultureInfo.InvariantCulture) + ",\n  \"AiTriggerCooldownSeconds\": " + aiTriggerCooldownSeconds.ToString("0.###", CultureInfo.InvariantCulture) + "\n}\n";
			string targetPath = configFilePath;
			int saveVersion;
			lock (ConfigSaveLock)
			{
				saveVersion = ++configSaveVersion;
			}
			ThreadPool.QueueUserWorkItem(delegate
			{
				try
				{
					lock (ConfigSaveLock)
					{
						if (saveVersion != configSaveVersion)
						{
							return;
						}
						File.WriteAllText(targetPath, contents, Encoding.UTF8);
					}
					Log("CONFIG saved");
				}
				catch (Exception ex)
				{
					LogError("SaveConfig write failed: " + RealExceptionMessage(ex));
				}
			});
		}
		catch (Exception ex)
		{
			LogError("SaveConfig failed: " + RealExceptionMessage(ex));
		}
	}

	public static void ReloadConfigFromFile()
	{
		LoadConfig();
	}

	public static void ClearDebugEntries()
	{
		lock (DebugLock)
		{
			DebugEntries.Clear();
			debugEntriesVersion++;
		}
	}

	private static int ReadConfigInt(string text, string name, int fallback)
	{
		string s = ReadConfigRawValue(text, name);
		if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
		{
			return fallback;
		}
		return result;
	}

	private static float ReadConfigFloat(string text, string name, float fallback)
	{
		string s = ReadConfigRawValue(text, name);
		if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			return fallback;
		}
		return result;
	}

	private static bool ReadConfigBool(string text, string name, bool fallback)
	{
		string text2 = ReadConfigRawValue(text, name);
		if (string.IsNullOrEmpty(text2))
		{
			return fallback;
		}
		if (string.Equals(text2, "true", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		if (string.Equals(text2, "false", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		return fallback;
	}

	private static string ReadConfigString(string text, string name, string fallback)
	{
		string text2 = ReadConfigRawValue(text, name);
		if (!string.IsNullOrEmpty(text2))
		{
			return text2;
		}
		return fallback;
	}

	private static string ReadProviderString(string text, string provider, string name, string fallback)
	{
		if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(provider) || string.IsNullOrEmpty(name))
		{
			return fallback;
		}
		string body = ExtractJsonObjectBody(text, provider);
		if (string.IsNullOrEmpty(body))
		{
			return fallback;
		}
		string text2 = ReadConfigRawValue(body, name);
		if (!string.IsNullOrEmpty(text2))
		{
			return text2;
		}
		return fallback;
	}

	private static string ExtractJsonObjectBody(string text, string objectName)
	{
		Match match = Regex.Match(text ?? "", "\"" + Regex.Escape(objectName) + "\"\\s*:\\s*\\{", RegexOptions.IgnoreCase);
		if (!match.Success)
		{
			return "";
		}
		int start = match.Index + match.Length;
		int depth = 1;
		bool inString = false;
		bool escaped = false;
		for (int i = start; i < text.Length; i++)
		{
			char c = text[i];
			if (inString)
			{
				if (escaped)
				{
					escaped = false;
				}
				else if (c == '\\')
				{
					escaped = true;
				}
				else if (c == '"')
				{
					inString = false;
				}
				continue;
			}
			if (c == '"')
			{
				inString = true;
			}
			else if (c == '{')
			{
				depth++;
			}
			else if (c == '}')
			{
				depth--;
				if (depth == 0)
				{
					return text.Substring(start, i - start);
				}
			}
		}
		return "";
	}

	private static string ReadConfigRawValue(string text, string name)
	{
		if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(name))
		{
			return "";
		}
		Match match = Regex.Match(text, "\"" + Regex.Escape(name) + "\"\\s*:\\s*(\"(?<str>(?:\\\\.|[^\"])*)\"|(?<raw>true|false|-?\\d+(\\.\\d+)?))", RegexOptions.IgnoreCase);
		if (!match.Success)
		{
			return "";
		}
		if (!match.Groups["str"].Success)
		{
			return match.Groups["raw"].Value;
		}
		return UnescapeJsonString(match.Groups["str"].Value);
	}

	private static int ClampInt(int value, int min, int max)
	{
		if (value < min)
		{
			return min;
		}
		if (value > max)
		{
			return max;
		}
		return value;
	}

	private static float ClampWindowFrameAlpha(float value)
	{
		if (value < 0.2f)
		{
			return 0.2f;
		}
		if (value > 1f)
		{
			return 1f;
		}
		return value;
	}

	private static string JsonBool(bool value)
	{
		if (!value)
		{
			return "false";
		}
		return "true";
	}

	private static string NormalizeDeepSeekModel(string value)
	{
		if (string.Equals(value, "deepseek-v4-pro", StringComparison.OrdinalIgnoreCase))
		{
			return "deepseek-v4-pro";
		}
		return "deepseek-v4-flash";
	}

	private static string NormalizeMimoModel(string value)
	{
		if (string.Equals(value, "mimo-v2.5", StringComparison.OrdinalIgnoreCase))
		{
			return "mimo-v2.5";
		}
		return "mimo-v2.5-pro";
	}

	private static string NormalizeBaseUrl(string value, string fallback)
	{
		string text = (value ?? "").Trim();
		if (string.IsNullOrEmpty(text))
		{
			text = fallback;
		}
		while (text.EndsWith("/", StringComparison.Ordinal))
		{
			text = text.Substring(0, text.Length - 1);
		}
		return text;
	}

	private static string NormalizeProvider(string value)
	{
		string text = (value ?? "").Trim();
		string compact = text.Replace(" ", "").Replace("_", "").Replace("-", "").Replace("（", "(").Replace("）", ")").ToLowerInvariant();
		if (compact == "mimo(plan)" || compact == "mimoplan" || compact == "planmimo")
		{
			return "MIMO_PLAN";
		}
		if (compact == "mimo(token)" || compact == "mimotoken" || compact == "tokenmimo")
		{
			return "MIMO_TOKEN";
		}
		if (string.Equals(text, "DeepSeek", StringComparison.OrdinalIgnoreCase))
		{
			return "DeepSeek";
		}
		return "DeepSeek";
	}

	private static void InitLog()
	{
		if (!EnableRuntimeFileLog)
		{
			logFilePath = null;
			return;
		}
		try
		{
			string path = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".";
			logFilePath = Path.Combine(path, "AICharacterMemoryDialogue.runtime.log");
			File.WriteAllText(logFilePath, DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " log start" + Environment.NewLine, Encoding.UTF8);
		}
		catch
		{
			logFilePath = null;
		}
	}

	private static void Log(string message)
	{
		if (!ShouldWriteRuntimeLog(message))
		{
			return;
		}
		WriteLog(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + message + Environment.NewLine);
	}

	private static void LogError(string message)
	{
		WriteLog(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " ERROR " + message + Environment.NewLine);
	}

	private static bool ShouldWriteRuntimeLog(string message)
	{
		if (DebugModeSetting)
		{
			return true;
		}
		string text = message ?? "";
		return text.StartsWith("DATA_CAPTURE_START", StringComparison.Ordinal)
			|| text.StartsWith("DATA_CAPTURE_END", StringComparison.Ordinal)
			|| text.StartsWith("PATCH_OPTIONAL", StringComparison.Ordinal)
			|| text.StartsWith("COMMAND_EVENT", StringComparison.Ordinal)
			|| text.StartsWith("ACTIVE_BUBBLE", StringComparison.Ordinal)
			|| text.StartsWith("AI_RESULT", StringComparison.Ordinal)
			|| text.StartsWith("CONFIG loaded", StringComparison.Ordinal)
			|| text.StartsWith("PROMPT_TEXT_BUILD_START", StringComparison.Ordinal)
			|| text.StartsWith("PROMPT_TEXT_BUILD_END", StringComparison.Ordinal)
			|| text.StartsWith("PERF_CAPTURE_STEP", StringComparison.Ordinal)
			|| text.StartsWith("PERF_MAIN_STEP", StringComparison.Ordinal)
			|| text.StartsWith("PERF_SELECT_STEP", StringComparison.Ordinal)
			|| text.StartsWith("PERF_TRACE", StringComparison.Ordinal)
			|| text.StartsWith("PROFILE_MAPPING loaded", StringComparison.Ordinal);
	}

	private static void WriteLog(string text)
	{
		if (string.IsNullOrEmpty(logFilePath))
		{
			return;
		}
		lock (LogLock)
		{
			PendingLogLines.Enqueue(text);
			if (logWriterRunning)
			{
				return;
			}
			logWriterRunning = true;
		}
		ThreadPool.QueueUserWorkItem(delegate
		{
			FlushLogQueue();
		});
	}

	private static void FlushLogQueue()
	{
		StringBuilder batch = new StringBuilder();
		while (true)
		{
			lock (LogLock)
			{
				while (PendingLogLines.Count > 0)
				{
					batch.Append(PendingLogLines.Dequeue());
				}
				if (batch.Length == 0)
				{
					logWriterRunning = false;
					return;
				}
			}
			try
			{
				File.AppendAllText(logFilePath, batch.ToString(), Encoding.UTF8);
				TrimRuntimeLogIfNeeded();
			}
			catch
			{
			}
			batch.Length = 0;
		}
	}

	private static void TrimRuntimeLogIfNeeded()
	{
		if (string.IsNullOrEmpty(logFilePath))
		{
			return;
		}
		try
		{
			FileInfo fileInfo = new FileInfo(logFilePath);
			if (!fileInfo.Exists || fileInfo.Length <= MaxRuntimeLogBytes)
			{
				return;
			}
			string text = File.ReadAllText(logFilePath, Encoding.UTF8);
			if (text.Length > RuntimeLogKeepChars)
			{
				text = text.Substring(text.Length - RuntimeLogKeepChars);
			}
			File.WriteAllText(logFilePath, DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " log trimmed" + Environment.NewLine + text, Encoding.UTF8);
		}
		catch
		{
		}
	}

	private static void EnsureHarmony()
	{
		Assembly assembly = FindLoadedAssembly("0Harmony");
		if ((object)assembly == null)
		{
			string text = FindHarmonyDllPath();
			if (!string.IsNullOrEmpty(text) && File.Exists(text))
			{
				assembly = Assembly.LoadFrom(text);
			}
		}
		if ((object)assembly == null)
		{
			throw new Exception("0Harmony assembly not found");
		}
	}

	private static string FindHarmonyDllPath()
	{
		string directoryName = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
		string text = FindGameRoot();
		string[] array = new string[3]
		{
			Path.Combine(directoryName ?? "", "0Harmony.dll"),
			Path.Combine(Path.Combine(text ?? "", "Mods"), "ModLoaderLite/0Harmony.dll"),
			Path.Combine(Path.Combine(text ?? "", "Mods"), "ModLoaderLite/Library/0Harmony.dll")
		};
		string[] array2 = array;
		foreach (string text2 in array2)
		{
			if (!string.IsNullOrEmpty(text2) && File.Exists(text2))
			{
				return text2;
			}
		}
		string root = Path.Combine(text ?? "", "Mods");
		string text3 = FindFileUnder(root, "0Harmony.dll", 4);
		if (!string.IsNullOrEmpty(text3))
		{
			return text3;
		}
		return FindFileUnder(FindWorkshopContentDir(text), "0Harmony.dll", 4);
	}

	private static string FindGameRoot()
	{
		string text = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
		while (!string.IsNullOrEmpty(text))
		{
			if (Directory.Exists(Path.Combine(text, "Amazing Cultivation Simulator_Data")) || File.Exists(Path.Combine(text, "Amazing Cultivation Simulator.exe")))
			{
				return text;
			}
			text = Directory.GetParent(text)?.FullName;
		}
		return null;
	}

	private static string FindWorkshopContentDir(string gameRoot)
	{
		if (string.IsNullOrEmpty(gameRoot))
		{
			return null;
		}
		for (DirectoryInfo directoryInfo = new DirectoryInfo(gameRoot); directoryInfo != null; directoryInfo = directoryInfo.Parent)
		{
			string text = Path.Combine(Path.Combine(directoryInfo.FullName, "workshop"), "content/955900");
			if (Directory.Exists(text))
			{
				return text;
			}
		}
		return null;
	}

	private static string FindFileUnder(string root, string fileName, int maxDepth)
	{
		if (string.IsNullOrEmpty(root) || !Directory.Exists(root) || maxDepth < 0)
		{
			return null;
		}
		try
		{
			string[] files = Directory.GetFiles(root, fileName, SearchOption.TopDirectoryOnly);
			if (files.Length > 0)
			{
				return files[0];
			}
			string[] directories = Directory.GetDirectories(root);
			foreach (string root2 in directories)
			{
				string text = FindFileUnder(root2, fileName, maxDepth - 1);
				if (!string.IsNullOrEmpty(text))
				{
					return text;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static void PatchMethod(string targetTypeName, string targetMethodName, string prefixName, string postfixName)
	{
		Type type = TypeByName(targetTypeName);
		if ((object)type == null)
		{
			throw new Exception("target type not found: " + targetTypeName);
		}
		MethodInfo method = FindNamedMethod(type, targetMethodName);
		PatchSingleMethod(method, prefixName, postfixName);
	}

	private static void PatchOptionalMethod(string targetTypeName, string targetMethodName, string prefixName, string postfixName)
	{
		try
		{
			Type type = TypeByName(targetTypeName);
			if ((object)type == null)
			{
				Log("PATCH_OPTIONAL_SKIP type=" + SafeLine(targetTypeName) + "; reason=type-not-found");
				return;
			}
			MethodInfo method = FindNamedMethod(type, targetMethodName);
			if ((object)method == null)
			{
				Log("PATCH_OPTIONAL_SKIP type=" + SafeLine(targetTypeName) + "; method=" + SafeLine(targetMethodName) + "; reason=method-not-found");
				return;
			}
			PatchSingleMethod(method, prefixName, postfixName);
			Log("PATCH_OPTIONAL_OK type=" + SafeLine(targetTypeName) + "; method=" + SafeLine(targetMethodName));
		}
		catch (Exception ex)
		{
			LogError("PATCH_OPTIONAL_FAILED type=" + SafeLine(targetTypeName) + "; method=" + SafeLine(targetMethodName) + "; error=" + RealExceptionMessage(ex));
		}
	}

	private static void PatchAllMethods(string targetTypeName, string targetMethodName, string prefixName, string postfixName)
	{
		Type type = TypeByName(targetTypeName);
		if ((object)type == null)
		{
			throw new Exception("target type not found: " + targetTypeName);
		}
		int patched = 0;
		MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		foreach (MethodInfo method in methods)
		{
			if ((object)method == null || method.Name != targetMethodName)
			{
				continue;
			}
			PatchSingleMethod(method, prefixName, postfixName);
			patched++;
		}
		if (patched == 0)
		{
			throw new Exception("patch method not found: " + targetTypeName + "." + targetMethodName);
		}
	}

	private static MethodInfo FindNamedMethod(Type type, string targetMethodName)
	{
		MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		foreach (MethodInfo method in methods)
		{
			if ((object)method != null && method.Name == targetMethodName)
			{
				return method;
			}
		}
		return null;
	}

	private static void PatchSingleMethod(MethodInfo method, string prefixName, string postfixName)
	{
		MethodInfo methodInfo = (string.IsNullOrEmpty(prefixName) ? null : typeof(AICharacterMemoryDialogueRuntime).GetMethod(prefixName, BindingFlags.Static | BindingFlags.Public));
		MethodInfo methodInfo2 = (string.IsNullOrEmpty(postfixName) ? null : typeof(AICharacterMemoryDialogueRuntime).GetMethod(postfixName, BindingFlags.Static | BindingFlags.Public));
		if ((object)method == null || (!string.IsNullOrEmpty(prefixName) && (object)methodInfo == null) || (!string.IsNullOrEmpty(postfixName) && (object)methodInfo2 == null))
		{
			throw new Exception("patch method not found");
		}
		Assembly assembly = FindLoadedAssembly("0Harmony");
		Type type2 = assembly.GetType("HarmonyLib.Harmony") ?? assembly.GetType("Harmony.HarmonyInstance");
		Type type3 = assembly.GetType("HarmonyLib.HarmonyMethod") ?? assembly.GetType("Harmony.HarmonyMethod");
		object obj = CreateHarmony(type2);
		object obj2 = (((object)methodInfo == null) ? null : Activator.CreateInstance(type3, methodInfo));
		object obj3 = (((object)methodInfo2 == null) ? null : Activator.CreateInstance(type3, methodInfo2));
		MethodInfo[] methods = type2.GetMethods();
		foreach (MethodInfo methodInfo3 in methods)
		{
			if (!(methodInfo3.Name != "Patch") && !methodInfo3.IsGenericMethod)
			{
				ParameterInfo[] parameters = methodInfo3.GetParameters();
				if (parameters.Length >= 3)
				{
					object[] array = new object[parameters.Length];
					array[0] = method;
					array[1] = obj2;
					array[2] = obj3;
					methodInfo3.Invoke(obj, array);
					return;
				}
			}
		}
		throw new Exception("Harmony Patch method not found");
	}

	private static object CreateHarmony(Type harmonyType)
	{
		ConstructorInfo constructor = harmonyType.GetConstructor(new Type[1] { typeof(string) });
		if ((object)constructor != null)
		{
			return constructor.Invoke(new object[1] { "local.ai.character.memory.dialogue" });
		}
		MethodInfo method = harmonyType.GetMethod("Create", BindingFlags.Static | BindingFlags.Public);
		if ((object)method != null)
		{
			return method.Invoke(null, new object[1] { "local.ai.character.memory.dialogue" });
		}
		return Activator.CreateInstance(harmonyType, "local.ai.character.memory.dialogue");
	}

	private static Assembly FindLoadedAssembly(string simpleName)
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			try
			{
				if (string.Equals(assembly.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase))
				{
					return assembly;
				}
			}
			catch
			{
			}
		}
		return null;
	}

	private static Type TypeByName(string fullName)
	{
		if (string.IsNullOrEmpty(fullName))
		{
			return null;
		}
		lock (ReflectionCacheLock)
		{
			Type cached;
			if (TypeLookupCache.TryGetValue(fullName, out cached))
			{
				return cached;
			}
			if (MissingTypeLookupCache.Contains(fullName))
			{
				return null;
			}
		}
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			try
			{
				Type type = assembly.GetType(fullName);
				if ((object)type != null)
				{
					lock (ReflectionCacheLock)
					{
						TypeLookupCache[fullName] = type;
					}
					return type;
				}
			}
			catch
			{
			}
		}
		lock (ReflectionCacheLock)
		{
			MissingTypeLookupCache.Add(fullName);
		}
		return null;
	}

	private static object GetFieldOrProperty(object obj, string name)
	{
		if (obj == null || string.IsNullOrEmpty(name))
		{
			return null;
		}
		Type type = (obj as Type) ?? obj.GetType();
		object obj2 = ((obj is Type) ? null : obj);
		try
		{
			MemberInfo member = GetCachedFieldOrProperty(type, name);
			FieldInfo field = member as FieldInfo;
			if (field != null)
			{
				return field.GetValue(obj2);
			}
			PropertyInfo property = member as PropertyInfo;
			if (property != null)
			{
				return property.GetValue(obj2, null);
			}
		}
		catch
		{
		}
		return null;
	}

	private static MemberInfo GetCachedFieldOrProperty(Type type, string name)
	{
		if ((object)type == null || string.IsNullOrEmpty(name))
		{
			return null;
		}
		string key = type.AssemblyQualifiedName + "|" + name;
		lock (ReflectionCacheLock)
		{
			MemberInfo cached;
			if (MemberLookupCache.TryGetValue(key, out cached))
			{
				return cached;
			}
			if (MissingMemberLookupCache.Contains(key))
			{
				return null;
			}
		}
		MemberInfo member = type.GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		if (member == null)
		{
			PropertyInfo property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null && property.GetIndexParameters().Length == 0)
			{
				member = property;
			}
		}
		lock (ReflectionCacheLock)
		{
			if (member == null)
			{
				MissingMemberLookupCache.Add(key);
			}
			else
			{
				MemberLookupCache[key] = member;
			}
		}
		return member;
	}

	private static object Invoke(object obj, string method, params object[] args)
	{
		if (obj == null || string.IsNullOrEmpty(method))
		{
			return null;
		}
		Type type = (obj as Type) ?? obj.GetType();
		object obj2 = ((obj is Type) ? null : obj);
		MethodInfo[] methods = GetCachedMethods(type, method, (args != null) ? args.Length : 0);
		foreach (MethodInfo methodInfo in methods)
		{
			ParameterInfo[] parameters = methodInfo.GetParameters();
			try
			{
				object[] invokeArgs;
				if (!TryPrepareInvokeArgs(parameters, args, out invokeArgs))
				{
					continue;
				}
				return methodInfo.Invoke(obj2, invokeArgs);
			}
			catch
			{
			}
		}
		return null;
	}

	private static MethodInfo[] GetCachedMethods(Type type, string method, int argCount)
	{
		if ((object)type == null || string.IsNullOrEmpty(method))
		{
			return new MethodInfo[0];
		}
		string key = type.AssemblyQualifiedName + "|" + method + "|" + argCount.ToString(CultureInfo.InvariantCulture);
		lock (ReflectionCacheLock)
		{
			MethodInfo[] cached;
			if (MethodLookupCache.TryGetValue(key, out cached))
			{
				return cached;
			}
		}
		List<MethodInfo> list = new List<MethodInfo>();
		MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		foreach (MethodInfo methodInfo in methods)
		{
			if (methodInfo.Name == method && methodInfo.GetParameters().Length == argCount)
			{
				list.Add(methodInfo);
			}
		}
		MethodInfo[] result = list.ToArray();
		lock (ReflectionCacheLock)
		{
			MethodLookupCache[key] = result;
		}
		return result;
	}

	private static bool TryPrepareInvokeArgs(ParameterInfo[] parameters, object[] args, out object[] invokeArgs)
	{
		invokeArgs = new object[parameters.Length];
		for (int i = 0; i < parameters.Length; i++)
		{
			object value = (args != null && i < args.Length) ? args[i] : null;
			Type targetType = parameters[i].ParameterType;
			if (value == null)
			{
				if (targetType.IsValueType && Nullable.GetUnderlyingType(targetType) == null)
				{
					return false;
				}
				invokeArgs[i] = null;
				continue;
			}
			Type valueType = value.GetType();
			if (targetType.IsAssignableFrom(valueType))
			{
				invokeArgs[i] = value;
				continue;
			}
			try
			{
				Type nullableType = Nullable.GetUnderlyingType(targetType) ?? targetType;
				if (nullableType.IsEnum)
				{
					if (value is string)
					{
						invokeArgs[i] = Enum.Parse(nullableType, (string)value);
					}
					else
					{
						invokeArgs[i] = Enum.ToObject(nullableType, value);
					}
					continue;
				}
				if (value is IConvertible && typeof(IConvertible).IsAssignableFrom(nullableType))
				{
					invokeArgs[i] = Convert.ChangeType(value, nullableType, CultureInfo.InvariantCulture);
					continue;
				}
			}
			catch
			{
			}
			return false;
		}
		return true;
	}

	private static object GetEnumValue(string enumTypeName, string valueName)
	{
		Type type = TypeByName(enumTypeName);
		if ((object)type == null || !type.IsEnum)
		{
			return null;
		}
		try
		{
			return Enum.Parse(type, valueName);
		}
		catch
		{
			return null;
		}
	}

	private static object GetWorldInstance()
	{
		Type obj = TypeByName("XiaWorld.World");
		return FirstNonNull(GetFieldOrProperty(obj, "Instance"), GetFieldOrProperty(obj, "inst"), GetFieldOrProperty(obj, "self"));
	}

	private static bool IsGameWorldReady(out int mapSignature)
	{
		mapSignature = 0;
		object worldInstance = GetWorldInstance();
		if (worldInstance == null)
		{
			return false;
		}
		object map = GetFieldOrProperty(worldInstance, "map");
		if (map == null)
		{
			return false;
		}
		object things = FirstNonNull(GetFieldOrProperty(map, "Things"), GetFieldOrProperty(map, "things"));
		if (things == null)
		{
			return false;
		}
		mapSignature = RuntimeHelpers.GetHashCode(map) ^ (RuntimeHelpers.GetHashCode(things) << 1);
		object npcs = FirstNonNull(Invoke(things, "GetActiveNpcs"), GetFieldOrProperty(things, "m_lisNpcs"), GetFieldOrProperty(things, "NpcList"), GetFieldOrProperty(things, "Npcs"));
		return npcs is IEnumerable && !(npcs is string);
	}

	private static object GetThingMgrInstance()
	{
		object worldInstance = GetWorldInstance();
		return FirstNonNull(GetFieldOrProperty(worldInstance, "ThingMgr"), GetFieldOrProperty(worldInstance, "thingMgr"), GetFieldOrProperty(TypeByName("XiaWorld.ThingMgr"), "Instance"));
	}

	private static object GetNpcMgrInstance()
	{
		object worldInstance = GetWorldInstance();
		return FirstNonNull(GetFieldOrProperty(worldInstance, "NpcMgr"), GetFieldOrProperty(worldInstance, "npcMgr"), GetFieldOrProperty(TypeByName("XiaWorld.NpcMgr"), "Instance"));
	}

	private static object GetMapThingsInstance()
	{
		object worldInstance = GetWorldInstance();
		object map = GetFieldOrProperty(worldInstance, "map");
		return FirstNonNull(GetFieldOrProperty(map, "Things"), GetFieldOrProperty(map, "things"));
	}

	private static object GetNpcEnumerable(bool preferActive)
	{
		object mapThings = GetMapThingsInstance();
		if (preferActive)
		{
			object active = Invoke(mapThings, "GetActiveNpcs");
			if (active is IEnumerable && !(active is string))
			{
				return active;
			}
		}
		object all = FirstNonNull(GetFieldOrProperty(mapThings, "m_lisNpcs"), GetFieldOrProperty(mapThings, "NpcList"), GetFieldOrProperty(mapThings, "Npcs"));
		if (all is IEnumerable && !(all is string))
		{
			return all;
		}
		if (!preferActive)
		{
			object active = Invoke(mapThings, "GetActiveNpcs");
			if (active is IEnumerable && !(active is string))
			{
				return active;
			}
		}
		return null;
	}

	private static int GetNpcKey(object npc)
	{
		if (TryConvertInt(FirstNonNull(GetFieldOrProperty(npc, "Key"), GetFieldOrProperty(npc, "key"), GetFieldOrProperty(npc, "MapKey"), Invoke(npc, "GetKey")), out var result))
		{
			return result;
		}
		return 0;
	}

	private static int GetMapGridKey(object thing)
	{
		if (thing == null)
		{
			return 0;
		}
		if (TryConvertInt(FirstNonNull(
			GetFieldOrProperty(thing, "BornGrid"),
			GetFieldOrProperty(thing, "bornGrid"),
			GetFieldOrProperty(thing, "GridKey"),
			GetFieldOrProperty(thing, "gridKey"),
			GetFieldOrProperty(thing, "MapGrid"),
			GetFieldOrProperty(thing, "mapGrid"),
			GetFieldOrProperty(thing, "PositionKey"),
			GetFieldOrProperty(thing, "positionKey"),
			GetFieldOrProperty(thing, "PosKey"),
			GetFieldOrProperty(thing, "posKey"),
			Invoke(thing, "GetGridKey"),
			Invoke(thing, "GetMapKey"),
			Invoke(thing, "GetPosKey"),
			GetFieldOrProperty(thing, "Key"),
			GetFieldOrProperty(thing, "key"),
			GetFieldOrProperty(thing, "MapKey"),
			Invoke(thing, "GetKey")), out var result))
		{
			return result;
		}
		return 0;
	}

	private static int GetNpcRelationId(object npc)
	{
		if (npc == null)
		{
			return 0;
		}
		object jobEngine = GetFieldOrProperty(npc, "JobEngine");
		if (TryConvertInt(FirstNonNull(GetFieldOrProperty(jobEngine, "NpcID"), GetFieldOrProperty(npc, "NpcID"), GetFieldOrProperty(npc, "ID"), GetFieldOrProperty(npc, "id")), out var result))
		{
			return result;
		}
		return 0;
	}

	private static string GetNpcName(object npc)
	{
		return FirstNonEmpty(Convert.ToString(Invoke(npc, "GetName")), Convert.ToString(GetFieldOrProperty(npc, "DisplayName")), Convert.ToString(GetFieldOrProperty(npc, "Name")), "未知角色");
	}

	private static string CollectObjectNames(object value, int limit)
	{
		List<string> list = CollectObjectNameList(value, limit);
		if (list.Count != 0)
		{
			return string.Join(" | ", list.ToArray());
		}
		return "";
	}

	private static List<string> CollectObjectNameList(object value, int limit)
	{
		if (!(value is IEnumerable enumerable))
		{
			return new List<string>();
		}
		List<string> list = new List<string>();
		foreach (object item in enumerable)
		{
			string displayName = GetDisplayName(GetDictionaryValue(item));
			if (!string.IsNullOrEmpty(displayName))
			{
				list.Add(displayName);
			}
			if (list.Count >= limit)
			{
				break;
			}
		}
		return list;
	}

	private static List<FeatureIdentity> CollectFeatureIdentities(object value, int limit)
	{
		List<FeatureIdentity> list = new List<FeatureIdentity>();
		if (!(value is IEnumerable enumerable) || value is string)
		{
			return list;
		}
		foreach (object item in enumerable)
		{
			object feature = GetDictionaryValue(item);
			string name = GetDisplayName(feature);
			string id = FirstNonEmpty(
				Convert.ToString(GetFieldOrProperty(feature, "Name")),
				Convert.ToString(GetFieldOrProperty(feature, "DefName")),
				Convert.ToString(GetFieldOrProperty(feature, "Id")),
				Convert.ToString(GetFieldOrProperty(feature, "ID")),
				Convert.ToString(GetFieldOrProperty(feature, "Key")),
				Convert.ToString(item));
			string text = GetFeatureDescriptionText(feature);
			if (!string.IsNullOrEmpty(name) || !string.IsNullOrEmpty(id))
			{
				list.Add(new FeatureIdentity { Id = id, Name = name, Text = text });
			}
			if (list.Count >= limit)
			{
				break;
			}
		}
		return list;
	}

	private static string GetFeatureDescriptionText(object feature)
	{
		object def = GetFieldOrProperty(feature, "def");
		string text = FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(def, "Desc")),
			Convert.ToString(GetFieldOrProperty(def, "Description")),
			Convert.ToString(GetFieldOrProperty(feature, "Desc")),
			Convert.ToString(GetFieldOrProperty(feature, "Description")));
		text = NormalizeInlineText(DecodeBasicXmlEntities(text));
		text = CleanFeatureDescriptionPlaceholders(text);
		if (text == "Desc." || text == "Desc" || text == "Description")
		{
			return "";
		}
		return text;
	}

	private static string CleanFeatureDescriptionPlaceholders(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		text = text
			.Replace("[HE]", "此人")
			.Replace("[HENAME]", "此人")
			.Replace("[NAME]", "此人");
		text = Regex.Replace(text, "\\[IT\\](?=的)", "此人");
		text = Regex.Replace(text, "\\[IT\\]", "");
		text = Regex.Replace(text, "\\[TXT\\]", "");
		text = Regex.Replace(text, "\\s+", " ");
		text = text.Replace("，。", "。").Replace("；。", "。").Replace("、。", "。");
		return text.Trim();
	}

	private static bool IsGenericFeatureText(string text)
	{
		text = NormalizeInlineText(text);
		return string.IsNullOrEmpty(text) || text == "一个特性" || text == "特性" || text == "Feature" || text == "FeatureDef";
	}

	private static object GetDictionaryValue(object entry)
	{
		object fieldOrProperty = GetFieldOrProperty(entry, "Value");
		return fieldOrProperty ?? entry;
	}

	private static string GetDisplayName(object obj)
	{
		if (obj == null)
		{
			return "";
		}
		string text = FirstNonEmpty(Convert.ToString(GetFieldOrProperty(obj, "DisplayName")), Convert.ToString(GetFieldOrProperty(obj, "Name")), Convert.ToString(GetFieldOrProperty(obj, "DefName")), Convert.ToString(Invoke(obj, "GetName")), Convert.ToString(Invoke(obj, "GetBaseName")));
		if (!string.IsNullOrEmpty(text))
		{
			return StripRichText(text);
		}
		object fieldOrProperty = GetFieldOrProperty(obj, "def");
		if (fieldOrProperty != null && !object.ReferenceEquals(fieldOrProperty, obj))
		{
			return GetDisplayName(fieldOrProperty);
		}
		return StripRichText(Convert.ToString(obj));
	}

	private static void AddPart(List<string> parts, string name, object value)
	{
		if (value != null)
		{
			string text = (value as string) ?? Convert.ToString(value, CultureInfo.InvariantCulture);
			text = StripRichText(text);
			if (!string.IsNullOrEmpty(text) && text != "none" && text != "None")
			{
				parts.Add(name + "=" + text);
			}
		}
	}

	private static string GetCleanDisplayText(object value)
	{
		if (value == null)
		{
			return "";
		}
		string text = value as string;
		if (string.IsNullOrEmpty(text))
		{
			text = GetDisplayName(value);
		}
		if (string.IsNullOrEmpty(text))
		{
			text = Convert.ToString(value, CultureInfo.InvariantCulture);
		}
		text = StripRichText(text ?? "").Trim();
		if (text == "none" || text == "None" || text == "null")
		{
			return "";
		}
		return text;
	}

	private static string GetDefinitionId(object value)
	{
		if (value == null)
		{
			return "";
		}
		string text = FirstNonEmpty(
			Convert.ToString(GetFieldOrProperty(value, "Name")),
			Convert.ToString(GetFieldOrProperty(value, "DefName")),
			Convert.ToString(GetFieldOrProperty(value, "Id")),
			Convert.ToString(GetFieldOrProperty(value, "ID")),
			Convert.ToString(GetFieldOrProperty(value, "Key")));
		text = StripRichText(text ?? "").Trim();
		if (text == "none" || text == "None" || text == "null")
		{
			return "";
		}
		return text;
	}

	private static bool SameText(string left, string right)
	{
		return string.Equals(left ?? "", right ?? "", StringComparison.OrdinalIgnoreCase);
	}

	private static void AddSummaryValueIfMeaningful(List<string> parts, string text, string key, string label)
	{
		string text2 = ReadSegment(text, key);
		if (!string.IsNullOrEmpty(text2) && text2 != "None" && text2 != "0")
		{
			parts.Add(label + ":" + text2);
		}
	}

	private static string ReadSegment(string text, string key)
	{
		if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(key))
		{
			return "";
		}
		Match match = Regex.Match(text, "(^|; )" + Regex.Escape(key) + "=([^;]+)");
		if (!match.Success)
		{
			return "";
		}
		return match.Groups[2].Value.Trim();
	}

	private static string TakePipeItems(string text, int count)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		string[] array = text.Split(new string[1] { " | " }, StringSplitOptions.RemoveEmptyEntries);
		List<string> list = new List<string>();
		string[] array2 = array;
		foreach (string text2 in array2)
		{
			string text3 = text2.Trim();
			if (!string.IsNullOrEmpty(text3))
			{
				list.Add(text3);
			}
			if (list.Count >= count)
			{
				break;
			}
		}
		return string.Join("；", list.ToArray());
	}

	private static string DistinctPipeItems(string text, int count)
	{
		if (string.IsNullOrEmpty(text) || count <= 0)
		{
			return "";
		}
		string[] array = text.Split(new string[1] { " | " }, StringSplitOptions.RemoveEmptyEntries);
		List<string> list = new List<string>();
		foreach (string item in array)
		{
			string value = (item ?? "").Trim();
			if (string.IsNullOrEmpty(value) || list.Contains(value))
			{
				continue;
			}
			list.Add(value);
			if (list.Count >= count)
			{
				break;
			}
		}
		return string.Join("、", list.ToArray());
	}

	private static object FirstNonNull(params object[] values)
	{
		if (values == null)
		{
			return null;
		}
		foreach (object obj in values)
		{
			if (obj != null)
			{
				return obj;
			}
		}
		return null;
	}

	private static string FirstNonEmpty(params string[] values)
	{
		if (values == null)
		{
			return "";
		}
		foreach (string text in values)
		{
			if (!string.IsNullOrEmpty(text) && text != "null")
			{
				return text;
			}
		}
		return "";
	}

	private static bool TryConvertInt(object value, out int result)
	{
		result = 0;
		try
		{
			if (value == null)
			{
				return false;
			}
			result = Convert.ToInt32(value, CultureInfo.InvariantCulture);
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static bool TryConvertFloat(object value, out float result)
	{
		result = 0f;
		try
		{
			if (value == null)
			{
				return false;
			}
			result = Convert.ToSingle(value, CultureInfo.InvariantCulture);
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static bool TryConvertBool(object value, out bool result)
	{
		result = false;
		try
		{
			if (value == null)
			{
				return false;
			}
			if (value is bool b)
			{
				result = b;
				return true;
			}
			string text = Convert.ToString(value, CultureInfo.InvariantCulture);
			if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase) || text == "1")
			{
				result = true;
				return true;
			}
			if (string.Equals(text, "false", StringComparison.OrdinalIgnoreCase) || text == "0")
			{
				result = false;
				return true;
			}
			return false;
		}
		catch
		{
			return false;
		}
	}

	private static string StripRichText(string text)
	{
		if (!string.IsNullOrEmpty(text))
		{
			return Regex.Replace(text, "<.*?>", "");
		}
		return "";
	}

	private static string NormalizeAiOutput(string text)
	{
		text = StripRichText(text ?? "").Trim();
		text = text.Replace("[AI润色]", "").Replace("AI输出=", "").Trim();
		return text.Trim('"', '“', '”', ' ', '\r', '\n', '\t');
	}

	private static string TrimToLength(string text, int maxLength)
	{
		if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
		{
			return text ?? "";
		}
		return text.Substring(0, maxLength) + "...";
	}

	private static string SafeLine(string text)
	{
		return (text ?? "").Replace("\r", "\\r").Replace("\n", "\\n");
	}

	private static string WebExceptionSummary(WebException ex)
	{
		string text = ex.Message;
		try
		{
			if (ex.Response != null)
			{
				using Stream stream = ex.Response.GetResponseStream();
				using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8);
				text = text + "; body=" + streamReader.ReadToEnd();
			}
		}
		catch
		{
		}
		return text;
	}

	private static string RealExceptionMessage(Exception ex)
	{
		Exception ex2 = ex;
		while (ex2 is TargetInvocationException && ex2.InnerException != null)
		{
			ex2 = ex2.InnerException;
		}
		return ex2.GetType().Name + ": " + ex2.Message;
	}
}





