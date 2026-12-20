using System;
using BackstagePass.QuickFilters.Model;
using RebirthClient.Menu.MusicLibrary;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BackstagePass.QuickFilters.Game;

/// <summary>Per-frame: finds the open song list, adds the chip bar, handles keys and clicks.</summary>
public class Driver : MonoBehaviour
{
    public Driver(IntPtr p) : base(p) { }
    float _nextLook, _textRefreshAt = -1, _relayoutAt = -1;
    bool _scanned, _gaveUp;

    void Update()
    {
        try { Tick(); }
        catch (Exception e) { Plugin.L.LogError("Quick Filters update: " + e); enabled = false; }
    }

    void Tick()
    {
        ModHubBridge.TryRegisterThrottled();
        if (_gaveUp || !Plugin.Enabled.Value || !Patches.FilterHooked) return;

        var ml = Library.Current;
        if (ml == null || !ml || !ml.isActiveAndEnabled)
        {
            if (Library.Typing) Library.Typing = false;
            if (Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + 0.5f;
            ml = UnityEngine.Object.FindObjectOfType<MusicLibrary>();
            if (ml == null || !ml.isActiveAndEnabled) { Library.Current = null; return; }
            Library.Current = ml;
            if (!_scanned) { _scanned = true; Library.ScanAll(); }
            if (!ChipBar.Built && !ChipBar.Build(ml)) { _gaveUp = true; return; }
            Library.LastTotal = Library.Total();
            if (Library.State.AnyActive) Library.Refresh(); else ChipBar.Render();
            _relayoutAt = Time.unscaledTime + 0.3f;   // the bar's width is known after the game's layout pass
        }

        var kb = Keyboard.current;
        if (kb == null) return;
        var st = Library.State;
        bool changed = false;

        if (Library.Typing)
        {
            changed |= TypeText(kb);
        }
        else
        {
            if (Pressed(kb.digit6Key, kb.numpad6Key)) { ChipBar.Focused = (ChipBar.Focused + st.Chips.Count - 1) % st.Chips.Count; ChipBar.Render(); }
            if (Pressed(kb.digit7Key, kb.numpad7Key)) { ChipBar.Focused = (ChipBar.Focused + 1) % st.Chips.Count; ChipBar.Render(); }
            if (Pressed(kb.digit8Key, kb.numpad8Key)) changed |= Change(-1);
            if (Pressed(kb.digit9Key, kb.numpad9Key)) changed |= Change(+1);
            if (Pressed(kb.digit0Key, kb.numpad0Key) && st.AnyActive) { st.ClearAll(); changed = true; ChipBar.Flash("Quick filters cleared"); }
            if (Pressed(kb.minusKey, kb.numpadMinusKey)) Library.ToggleFavourite();
        }

        var mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
        {
            int hit = ChipBar.Hit(mouse.position.ReadValue());
            if (hit >= 0)
            {
                ChipBar.Focused = hit;
                changed |= Change(mouse.rightButton.wasPressedThisFrame ? -1 : +1);
            }
        }

        if (changed) Library.Refresh();
        if (_textRefreshAt > 0 && Time.unscaledTime >= _textRefreshAt) { _textRefreshAt = -1; Library.Refresh(); }
        ChipBar.TickFlash();
        if (_relayoutAt > 0 && Time.unscaledTime >= _relayoutAt) { _relayoutAt = -1; ChipBar.Render(); }
    }

    static bool Pressed(params UnityEngine.InputSystem.Controls.KeyControl[] keys)
    {
        foreach (var k in keys) if (k != null && k.wasPressedThisFrame) return true;
        return false;
    }

    bool Change(int d)
    {
        var st = Library.State;
        var chip = st.Chips[ChipBar.Focused];
        if (chip.Key == FilterState.Text) { Library.Typing = true; ChipBar.Render(); return false; }
        if (chip.Choices.Count <= 1) { ChipBar.Flash(chip.Key == FilterState.Charter ? "No charters found" : "Nothing to choose"); return false; }
        chip.Step(d);
        if (chip.Key == FilterState.Fav && chip.Active && st.Favourites.Count == 0) ChipBar.Flash("No favourites yet: press [-] on a song");
        return true;
    }

    bool TypeText(Keyboard kb)
    {
        var st = Library.State;
        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { Library.Typing = false; st.SyncText(); return true; }
        if (kb.escapeKey.wasPressedThisFrame) { Library.Typing = false; st.TextQuery = ""; st.SyncText(); return true; }
        bool edited = false;
        if (kb.backspaceKey.wasPressedThisFrame && st.TextQuery.Length > 0) { st.TextQuery = st.TextQuery[..^1]; edited = true; }
        if (kb.spaceKey.wasPressedThisFrame && st.TextQuery.Length < 40) { st.TextQuery += " "; edited = true; }
        for (Key k = Key.A; k <= Key.Z; k++)
            if (kb[k].wasPressedThisFrame && st.TextQuery.Length < 40) { st.TextQuery += (char)('a' + (k - Key.A)); edited = true; }
        for (Key k = Key.Digit1; k <= Key.Digit0; k++)
            if (kb[k].wasPressedThisFrame && st.TextQuery.Length < 40) { st.TextQuery += k == Key.Digit0 ? '0' : (char)('1' + (k - Key.Digit1)); edited = true; }
        if (edited) { st.SyncText(); Library.State[FilterState.Text].Index = string.IsNullOrWhiteSpace(st.TextQuery) ? 0 : 1; ChipBar.Render(); _textRefreshAt = Time.unscaledTime + 0.35f; }
        return false;
    }
}
