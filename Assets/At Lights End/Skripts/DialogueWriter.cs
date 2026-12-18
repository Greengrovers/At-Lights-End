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
            "[reset] Standardtempo und Effekte zurücksetzen\n[event=Thunder] Szenenaktion oder Video-ID";
        private static readonly Regex Commands = new Regex(
            @"\[(?:(speed|pause)=(\d+(?:[.,]\d+)?)|(event)=([^\]\r\n]+)|(wait|shake|wave|fade|reset))\]",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private readonly List<(int offset, string command, string value)> cues = new();
        private readonly TMP_Text body;
        private readonly DialogueAsset.Writing settings;
        private readonly Action<string> trigger;
        private readonly bool preview;
        private readonly string[] effects;
        private readonly float[] appeared;
        private int cursor, cue, end;
        private float clock, delay, rate, nextSound, fadeUntil;
        private bool motion, disposed, skipping;
        private string effect;
        public bool Waiting { get; private set; }
        public bool Complete { get; private set; }
        public int Page => body.pageToDisplay;
        public int Pages => Mathf.Max(1, body.textInfo.pageCount);
        public bool Fading => clock < fadeUntil;
        public bool Animated => motion || Fading;

        public static string PlainText(string source) => Commands.Replace(source ?? "", "");

        public DialogueWriter(TMP_Text label, DialogueAsset.Writing options, string source,
            string player, Action<string> onEvent, bool isPreview = false)
        {
            body = label;
            settings = options ?? new DialogueAsset.Writing();
            trigger = onEvent;
            preview = isPreview;
            rate = settings.charactersPerSecond;
            var text = new StringBuilder();
            int start = 0;
            // Expand the name after tokenization so user input cannot trigger events.
            source ??= "";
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
        }

        private void SetPageEnd()
        {
            end = cursor;
            while (end < effects.Length && body.textInfo.characterInfo[end].pageNumber < Page) end++;
            Complete = Waiting = motion = false;
            skipping = !settings.enabled;
            delay = 0;
        }

        // Return false only when the controller should advance to a new line.
        public bool Advance()
        {
            if (Waiting) { Waiting = false; delay = 0; }
            else if (!Complete || clock < fadeUntil)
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
            clock += dt;
            if (Animated || clock - dt < fadeUntil) body.SetVerticesDirty();
            if (Waiting || Complete) return;
            delay -= dt;
            while (skipping || delay <= 0)
            {
                bool last = cursor >= effects.Length;
                if (cursor >= end && !last) break;
                int offset = last ? int.MaxValue : body.textInfo.characterInfo[cursor].index;
                while (cue < cues.Count && cues[cue].offset <= offset)
                {
                    var c = cues[cue++];
                    if (c.command == "event")
                    {
                        trigger?.Invoke(c.value);
                        if (disposed || (!preview && PlayerSession.BlocksWorldInput)) return;
                        continue;
                    }
                    if (!settings.enabled) continue;
                    float.TryParse(c.value.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out float value);
                    switch (c.command)
                    {
                        case "speed": rate = Mathf.Clamp(value, 1, 1000); break;
                        case "pause": if (!skipping) delay += value; break;
                        case "wait": if (!skipping) { Waiting = true; return; } break;
                        case "reset": rate = settings.charactersPerSecond; effect = null; break;
                        default: effect = c.command; break;
                    }
                    if (!skipping && delay > 0) return;
                }
                if (last) break;
                char ch = body.textInfo.characterInfo[cursor].character;
                effects[cursor] = effect == "fade" && skipping ? null : effect;
                appeared[cursor] = clock;
                if (effect == "wave" || effect == "shake") motion = true;
                if (effects[cursor] == "fade") fadeUntil = clock + FadeDuration;
                body.maxVisibleCharacters = ++cursor;
                if (skipping) continue;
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
