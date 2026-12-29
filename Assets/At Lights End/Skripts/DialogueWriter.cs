using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace AtLightsEnd
{
    // One playback cursor for both the Inspector and the game. Offsets in the
    // script are UTF-16 indices, while TMP counts rendered characters.
    public sealed class DialogueWriter : IDisposable
    {
        public const string Help = "[speed=30] Zeichen/s   [pause=1.5] Sekunden   [wait] bis Weiter\n" +
            "[wave] Welle   [shake] Zittern   [fade] Einblenden\n" +
            "[zoom] Zoom der Zeile starten (sonst am Anfang)   [reset] weich auszoomen und Texteffekte zurücksetzen\n[event=Thunder] Szenenaktion oder Video-ID\n" +
            "[event=Screenshake 2 length=3] Stufe 1–5, Länge in Sekunden (Standard 1 s)\n" +
            "\\ am Zeilenende + Enter ergibt im Spiel ein Leerzeichen. Enter allein bleibt ein Umbruch.";
        private static readonly Regex SoftBreak = new Regex(@"[ \t]*\\[ \t]*(?:\r\n?|\n)[ \t]*");
        private static string JoinLines(string source) => SoftBreak.Replace(source ?? "", " ");
        private static readonly Regex Commands = new Regex(
            @"\[(?:(speed|pause)=(\d+(?:[.,]\d+)?)|(event)=([^\]\r\n]+)|(wait|shake|wave|fade|zoom|reset))\]",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private readonly List<(int offset, string command, string value)> cues = new();
        private readonly TMP_Text body;
        private readonly DialogueAsset.Writing settings;
        private readonly Action<string> trigger;
        private readonly Action<bool> zoom;
        private readonly bool preview;
        private readonly string[] effects;
        private readonly float[] appeared;
        private int cursor, cue, end;
        private float clock, delay, rate, nextSound, fadeUntil;
        private bool motion, disposed, skipping;
        private bool animations;
        private bool Typing => settings.enabled && (preview || MainMenuSettings.TypingEnabled);
        private bool Animations => settings.animationsEnabled && (preview || MainMenuSettings.AnimationsEnabled);
        private string effect;
        public bool Waiting { get; private set; }
        public bool Complete { get; private set; }
        public int Page => body.pageToDisplay;
        public int Pages => Mathf.Max(1, body.textInfo.pageCount);
        public bool Fading => animations && clock < fadeUntil;
        public bool Animated => animations && (motion || Fading);

        public static string PlainText(string source) => Commands.Replace(JoinLines(source), "");

        public DialogueWriter(TMP_Text label, DialogueAsset.Writing options, string source,
            string player, Action<string> onEvent, bool isPreview = false, Action<bool> onZoom = null)
        {
            body = label;
            settings = options ?? new DialogueAsset.Writing();
            trigger = onEvent;
            zoom = onZoom;
            preview = isPreview;
            rate = settings.charactersPerSecond;
            var text = new StringBuilder();
            int start = 0;
            // Expand the name after tokenization so user input cannot trigger events.
            source = JoinLines(source);
            foreach (Match m in Commands.Matches(source))
            {
                text.Append(source.Substring(start, m.Index - start).Replace("{playerName}", player));
                string cmd = m.Groups[1].Value + m.Groups[3].Value + m.Groups[5].Value;
                cues.Add((text.Length, cmd.ToLowerInvariant(), (m.Groups[2].Value + m.Groups[4].Value).Trim()));
                start = m.Index + m.Length;
            }
            text.Append(source.Substring(start).Replace("{playerName}", player));
            body.text = text.ToString();
            body.pageToDisplay = 1;
            body.maxVisibleCharacters = 0;
            body.ForceMeshUpdate();
            effects = new string[body.textInfo.characterCount];
            appeared = new float[effects.Length];
            body.OnPreRenderText += Animate;
            SetPageEnd();
            if (!animations) zoom?.Invoke(false);
            else if (!cues.Exists(c => c.command == "zoom")) zoom?.Invoke(true);
        }

        private void SetPageEnd()
        {
            end = cursor;
            while (end < effects.Length && body.textInfo.characterInfo[end].pageNumber < Page) end++;
            Complete = Waiting = motion = false;
            skipping = false;
            animations = Animations;
            delay = 0;
        }

        // Return false only when the controller should advance to a new line.
        public bool Advance()
        {
            if (Waiting) { Waiting = false; delay = 0; }
            else if (!Complete || Fading)
            {
                skipping = true;
                fadeUntil = 0;
                for (int i = 0; i < cursor; i++)
                    if (effects[i] == "fade") effects[i] = null;
                body.SetVerticesDirty();
            }
            else
            {
                if (Page >= Pages) return false;
                body.pageToDisplay++;
                body.ForceMeshUpdate();
                SetPageEnd();
            }
            Tick(0);
            return true;
        }

        public void Tick(float dt)
        {
            if (disposed || (!preview && PlayerSession.BlocksWorldInput)) return;
            bool animate = Animations;
            if (animations != animate)
            {
                animations = animate;
                if (!animate)
                {
                    rate = settings.charactersPerSecond;
                    delay = fadeUntil = 0;
                    Waiting = motion = false;
                    effect = null;
                    Array.Clear(effects, 0, cursor);
                    zoom?.Invoke(false);
                }
                body.SetVerticesDirty();
            }
            clock += dt;
            if (Animated || clock - dt < fadeUntil) body.SetVerticesDirty();
            if (Complete) return;
            bool instant = skipping || !Typing;
            if (instant) Waiting = false;
            if (Waiting) return;
            delay -= dt;
            while (instant || delay <= 0)
            {
                bool last = cursor >= effects.Length;
                if (cursor >= end && !last) break;
                int offset = last ? int.MaxValue : body.textInfo.characterInfo[cursor].index;
                while (cue < cues.Count && cues[cue].offset <= offset)
                {
                    var c = cues[cue++];
                    if (!animations) continue;
                    if (c.command == "event")
                    {
                        trigger?.Invoke(c.value);
                        if (disposed || (!preview && PlayerSession.BlocksWorldInput)) return;
                        continue;
                    }
                    float.TryParse(c.value.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out float value);
                    switch (c.command)
                    {
                        case "speed": rate = Mathf.Clamp(value, 1, 1000); break;
                        case "pause": if (!instant) delay += value; break;
                        case "wait": if (!instant) { Waiting = true; return; } break;
                        case "zoom": zoom?.Invoke(true); break;
                        case "reset": rate = settings.charactersPerSecond; effect = null; zoom?.Invoke(false); break;
                        default: effect = c.command; break;
                    }
                    if (!instant && delay > 0) return;
                }
                if (last) break;
                char ch = body.textInfo.characterInfo[cursor].character;
                effects[cursor] = effect == "fade" && skipping ? null : effect;
                appeared[cursor] = clock;
                if (effect == "wave" || effect == "shake") motion = true;
                if (effects[cursor] == "fade") fadeUntil = clock + FadeDuration;
                body.maxVisibleCharacters = ++cursor;
                if (instant) continue;
                if (!preview && settings.typingSound && !char.IsWhiteSpace(ch) && clock >= nextSound)
                {
                    GameAudio.PlayEffect(settings.typingSound);
                    nextSound = clock + .055f;
                }
                delay += 1f / Mathf.Max(1, rate);
                if (ch == ',') delay += settings.commaPause;
                if (ch == '.' || ch == '?' || ch == '!') delay += settings.sentencePause;
                if (cursor == end && (cursor < effects.Length || cue == cues.Count)) break;
            }
            Complete = cursor == end && (cursor < effects.Length || cue == cues.Count);
        }

        private float FadeDuration => .32f / Mathf.Max(.1f, settings.animationSpeed);
        private void Animate(TMP_TextInfo info)
        {
            if (!animations) return;
            float t = clock * settings.animationSpeed;
            for (int i = 0; i < Mathf.Min(cursor, info.characterCount); i++)
            {
                var c = info.characterInfo[i];
                if (!c.isVisible || c.pageNumber + 1 != Page || effects[i] == null) continue;
                var mesh = info.meshInfo[c.materialReferenceIndex];
                Vector3 shift = Vector3.zero;
                float alpha = 1;
                switch (effects[i])
                {
                    case "wave": shift.y = Mathf.Sin(6 * t + i * .55f) * settings.animationStrength; break;
                    case "shake":
                        float seed = Mathf.Floor(t * 22) * 13.37f + i * 31.7f;
                        shift = new Vector3(Mathf.Sin(seed), Mathf.Sin(seed * 3.17f)) * settings.animationStrength;
                        break;
                    case "fade": alpha = Mathf.Clamp01((clock - appeared[i]) / FadeDuration); break;
                }
                for (int v = c.vertexIndex; v < c.vertexIndex + 4; v++)
                {
                    mesh.vertices[v] += shift;
                    mesh.colors32[v].a = (byte)(mesh.colors32[v].a * alpha);
                }
            }
        }

        public void Dispose()
        {
            disposed = true;
            if (body != null) body.OnPreRenderText -= Animate;
        }
    }
}
