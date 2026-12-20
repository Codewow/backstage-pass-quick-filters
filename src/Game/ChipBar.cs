using System;
using System.Collections.Generic;
using BackstagePass.QuickFilters.Model;
using Gilzoide.FlexUi;
using Gilzoide.FlexUi.Yoga;
using RebirthClient.Menu.MusicLibrary;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BackstagePass.QuickFilters.Game;

/// <summary>
/// The chip rows above the Quickplay song list. Built from clones of the list's own header (so the game's flex layout
/// stacks them and the list shrinks to fit) and of its "Sort By" text (same font and style).
/// </summary>
internal static class ChipBar
{
    static readonly Color Idle = new(0.10f, 0.12f, 0.22f, 0.85f), On = new(0.20f, 0.32f, 0.70f, 0.95f),
        Focus = new(0.95f, 0.62f, 0.15f, 1f), TextIdle = new(0.75f, 0.78f, 0.85f, 1f), TextOn = Color.white;

    static GameObject _root;
    static FlexLayout _rootFlex;
    const float RowH = 26f, Gap = 5f, PadX = 8f;
    static float _lastHeight, _listHeight = -1;
    static FlexLayout _list;
    static readonly List<(RectTransform Rt, Image Bg, TMP_Text Text)> _chips = new();
    static TMP_Text _status;
    static RectTransform _statusRt;
    static string _flash; static float _flashUntil;
    public static int Focused;

    public static bool Built => _root != null && _root.Pointer != IntPtr.Zero && _root;

    public static bool Build(MusicLibrary ml)
    {
        try
        {
            var col = ml.transform.Find("ScreenSafeZone/Columns/SongListColumn");
            var header = col?.Find("ColumnHeader");
            var sortBox = header?.Find("SortingTextContainer");
            var sortText = sortBox?.Find("SortTypeValue");
            if (col == null || header == null || sortBox == null || sortText == null)
            {
                Plugin.L.LogWarning("Song list layout not as expected; chip bar not added");
                return false;
            }

            _root = UnityEngine.Object.Instantiate(header.gameObject, col);
            _root.name = "BackstagePass.QuickFilters";
            for (int i = _root.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(_root.transform.GetChild(i).gameObject);
            _root.transform.SetSiblingIndex(header.GetSiblingIndex() + 1);
            var fl = _root.GetComponent<FlexLayout>();
            _rootFlex = fl;
            fl.Height = new YGValue(RowH * 3, Unit.Point);
            fl.MinHeight = new YGValue(0, Unit.Point);
            fl.MarginBottom = new YGValue(6, Unit.Point);
            fl.FlexShrink = 0;

            // Let the song list give up the space the bar takes (instead of being pushed below the screen).
            _list = col.Find("Song List")?.GetComponent<FlexLayout>();
            _listHeight = -1;
            if (_list != null && _list.Height.Unit == Unit.Point) _listHeight = _list.Height.Value;
            else Plugin.L.LogWarning("Song list height is not a fixed size; the list may extend under the bottom bar");
            _lastHeight = 0;

            _chips.Clear();
            var chips = Library.State.Chips;
            for (int i = 0; i <= chips.Count; i++) _chips.Add(MakeChip(sortBox.gameObject, sortText.gameObject, i == chips.Count ? "status" : chips[i].Key));
            _status = _chips[^1].Text;
            _statusRt = _chips[^1].Rt;
            _chips[^1].Bg.color = new Color(0, 0, 0, 0);
            _chips.RemoveAt(_chips.Count - 1);
            Render();
            Plugin.L.LogInfo("Chip bar added to the song list");
            return true;
        }
        catch (Exception e)
        {
            Plugin.L.LogError("Building the chip bar failed: " + e);
            if (_root) UnityEngine.Object.Destroy(_root);
            _root = null;
            return false;
        }
    }

    static (RectTransform, Image, TMP_Text) MakeChip(GameObject boxTemplate, GameObject textTemplate, string name)
    {
        var box = UnityEngine.Object.Instantiate(boxTemplate, _root.transform);
        box.name = "Chip." + name;
        for (int i = box.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(box.transform.GetChild(i).gameObject);
        StripFlex(box);
        var brt = box.GetComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = new Vector2(0, 1); brt.pivot = new Vector2(0, 1);
        var bg = box.GetComponent<Image>() ?? box.AddComponent<Image>();
        bg.raycastTarget = false;
        var t = UnityEngine.Object.Instantiate(textTemplate, box.transform);
        t.name = "Label";
        var loc = t.GetComponent("LocalizeText");
        if (loc != null) UnityEngine.Object.DestroyImmediate(loc);
        StripFlex(t);
        var trt = t.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.pivot = new Vector2(0.5f, 0.5f);
        trt.offsetMin = new Vector2(PadX, 0); trt.offsetMax = new Vector2(-PadX, 0);
        var tmp = t.GetComponent<TMP_Text>();
        tmp.enableWordWrapping = false;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.alignment = TextAlignmentOptions.MidlineLeft;
        tmp.fontSize = 15f;
        tmp.raycastTarget = false;
        return (box.GetComponent<RectTransform>(), bg, tmp);
    }

    static void StripFlex(GameObject go)
    {
        var f = go.GetComponent<FlexLayout>();
        if (f != null) UnityEngine.Object.DestroyImmediate(f);
    }

    /// <summary>Places the chips left to right, wrapping at the bar's width; resizes the bar to fit.</summary>
    static void Layout()
    {
        var rootRt = _root.GetComponent<RectTransform>();
        float width = rootRt.rect.width;
        if (width < 100) width = 560;
        float x = 0, y = 0;
        int n = _chips.Count + (_status != null ? 1 : 0);
        for (int i = 0; i < n; i++)
        {
            bool isStatus = i == _chips.Count;
            var rt = isStatus ? _statusRt : _chips[i].Rt;
            var text = isStatus ? _status : _chips[i].Text;
            float w = Math.Min(width, text.GetPreferredValues(text.text).x + PadX * 2 + 2);
            if (isStatus) { w = width; if (x > 0) { x = 0; y += RowH + Gap; } }
            else if (x > 0 && x + w > width) { x = 0; y += RowH + Gap; }
            rt.sizeDelta = new Vector2(w, RowH);
            rt.anchoredPosition = new Vector2(x, -y);
            x += w + Gap;
        }
        float h = y + RowH;
        if (Math.Abs(h - _lastHeight) > 0.5f)
        {
            _lastHeight = h;
            _rootFlex.Height = new YGValue(h, Unit.Point);
            // The list has a fixed height and its column grows with its content: give the bar's room back.
            if (_list != null && _listHeight > 0) _list.Height = new YGValue(Math.Max(200f, _listHeight - h - 6f), Unit.Point);
        }
    }

    public static void Render()
    {
        if (!Built) return;
        var chips = Library.State.Chips;
        for (int i = 0; i < _chips.Count && i < chips.Count; i++)
        {
            var c = chips[i]; var (rt, bg, text) = _chips[i];
            bool typing = Library.Typing && c.Key == FilterState.Text;
            string value = typing ? "\"" + Library.State.TextQuery + "_\"" : c.Value;
            text.text = $"{c.Name}: {value}";
            bool focus = i == Focused;
            bg.color = focus ? Focus : (c.Active ? On : Idle);
            text.color = focus ? Color.black : (c.Active ? TextOn : TextIdle);
        }
        if (_status != null)
        {
            string msg = Time.unscaledTime < _flashUntil ? _flash : null;
            int shown = Library.LastShown, total = Library.LastTotal;
            string count = Library.State.AnyActive && shown >= 0 ? $"{shown:N0} of {total:N0} songs" : "";
            string help = Library.Typing ? "type to filter · Enter done · Esc clear" : "[6][7] pick  [8][9] change  [0] clear  [-] favourite";
            _status.text = string.Join("   ", new[] { msg ?? count, help }).Trim();
        }
        Layout();
    }

    public static void Flash(string msg) { _flash = msg; _flashUntil = Time.unscaledTime + 2.5f; _flashShown = true; Render(); }

    static bool _flashShown;
    /// <summary>Redraws once when a flash message expires.</summary>
    public static void TickFlash() { if (_flashShown && Time.unscaledTime >= _flashUntil) { _flashShown = false; Render(); } }

    /// <summary>Index of the chip under the mouse, or -1.</summary>
    public static int Hit(Vector2 screen)
    {
        if (!Built) return -1;
        var canvas = _root.GetComponentInParent<Canvas>();
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        for (int i = 0; i < _chips.Count; i++)
            if (_chips[i].Rt && RectTransformUtility.RectangleContainsScreenPoint(_chips[i].Rt, screen, cam)) return i;
        return -1;
    }
}
