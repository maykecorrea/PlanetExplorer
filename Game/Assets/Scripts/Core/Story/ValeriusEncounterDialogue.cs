using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    /// <summary>Quem fala numa linha do encontro: decide em cima de quem o balão aparece.</summary>
    public enum EncounterSpeakerRole
    {
        Mentor = 0,   // Valerius Korr (balão sobre ele, no topo do morro)
        Hero = 1,     // o herói do jogador
        Narrator = 2  // "Crônicas de ANU": legenda centralizada, sem rabicho
    }

    /// <summary>
    /// Diálogo Herói × Valerius Korr logo depois do vídeo de meditação (Cap. I, porta da caverna).
    /// As falas vêm da fonte canônica do jogo (<see cref="Chapter01KharDunState.TriggerValeriusKorrEncounter"/>,
    /// que segue o LIVRO_CRONICAS_DE_ANU) — nenhuma fala nova inventada aqui.
    /// </summary>
    public static class ValeriusEncounterDialogue
    {
        public const string MentorSpeaker = "Valerius Korr";
        public const string NarratorSpeaker = "Crônicas de ANU";

        /// <summary>Id gravado no save quando o diálogo terminou ou foi pulado (não repete).</summary>
        public const string DialogueSeenId = "valerius_korr_encounter_dialogue";

        public static List<Chapter01DialogueLine> BuildLines(string heroName)
        {
            var st = new Chapter01KharDunState();
            st.TriggerValeriusKorrEncounter(string.IsNullOrWhiteSpace(heroName) ? "Kael" : heroName.Trim());
            var list = new List<Chapter01DialogueLine>();
            if (st.ActiveDialogueQueue == null) return list;
            foreach (var l in st.ActiveDialogueQueue)
            {
                if (l == null || string.IsNullOrWhiteSpace(l.Text)) continue;
                list.Add(new Chapter01DialogueLine
                {
                    Speaker = l.Speaker,
                    PortraitKey = l.PortraitKey,
                    VideoCueId = l.VideoCueId,
                    Text = CleanStageDirections(l.Text)
                });
            }
            return list;
        }

        public static EncounterSpeakerRole RoleOf(Chapter01DialogueLine line)
        {
            if (line == null) return EncounterSpeakerRole.Narrator;
            string key = (line.PortraitKey ?? "").Trim();
            if (key.Length > 0)
            {
                if (key.IndexOf("dwarf", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    key.IndexOf("anao", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    key.IndexOf("koor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    key.IndexOf("gurim", StringComparison.OrdinalIgnoreCase) >= 0)
                    return EncounterSpeakerRole.Mentor;
                if (string.Equals(key, "hero", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(key, "protagonist", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(key, "player", StringComparison.OrdinalIgnoreCase))
                    return EncounterSpeakerRole.Hero;
                if (string.Equals(key, "narrator", StringComparison.OrdinalIgnoreCase))
                    return EncounterSpeakerRole.Narrator;
            }
            if (string.Equals(line.Speaker, MentorSpeaker, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(line.Speaker, "O Anão", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(line.Speaker, "The Dwarf", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(line.Speaker, "Mestre Anão", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(line.Speaker, "Master Dwarf", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(line.Speaker, "Gurim Korr", StringComparison.OrdinalIgnoreCase))
                return EncounterSpeakerRole.Mentor;
            if (string.Equals(line.Speaker, NarratorSpeaker, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(line.Speaker, "Chronicles of ANU", StringComparison.OrdinalIgnoreCase))
                return EncounterSpeakerRole.Narrator;
            return EncounterSpeakerRole.Hero;
        }

        /// <summary>"*Riso curto pelo nariz* 'Sair daqui'..." → "(riso curto pelo nariz) 'Sair daqui'..." (balão não mostra asteriscos).</summary>
        public static string CleanStageDirections(string text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            var sb = new System.Text.StringBuilder(text.Length);
            bool open = false;
            foreach (char c in text)
            {
                if (c == '*')
                {
                    sb.Append(open ? ')' : '(');
                    open = !open;
                    continue;
                }
                sb.Append(c);
            }
            if (open) sb.Append(')');
            string s = sb.ToString();
            if (s.StartsWith("(") && s.Length > 1) s = "(" + char.ToLowerInvariant(s[1]) + s.Substring(2);
            return s;
        }
    }

    /// <summary>
    /// Sequência pura de balões: texto "datilografado" por tempo, 1º toque completa a linha, 2º avança, Esc pula tudo.
    /// </summary>
    public sealed class SpeechBalloonSequence
    {
        public const float CharsPerSecond = 46f;

        private readonly List<Chapter01DialogueLine> _lines;
        private float _lineTime;

        public SpeechBalloonSequence(IEnumerable<Chapter01DialogueLine> lines)
        {
            _lines = new List<Chapter01DialogueLine>();
            if (lines != null)
                foreach (var l in lines)
                    if (l != null && !string.IsNullOrWhiteSpace(l.Text)) _lines.Add(l);
            Index = 0;
        }

        public int Index { get; private set; }
        public int Count => _lines.Count;
        public bool IsFinished { get; private set; }
        public bool WasSkipped { get; private set; }
        public Chapter01DialogueLine Current => !IsFinished && Index < _lines.Count ? _lines[Index] : null;
        public bool IsLastLine => Index >= _lines.Count - 1;

        /// <summary>Quantos caracteres da linha atual estão visíveis.</summary>
        public int VisibleChars
        {
            get
            {
                var c = Current;
                if (c == null) return 0;
                return Math.Min(c.Text.Length, (int)(_lineTime * CharsPerSecond));
            }
        }

        public bool IsLineFullyRevealed => Current == null || VisibleChars >= Current.Text.Length;

        public void Start()
        {
            Index = 0;
            _lineTime = 0f;
            IsFinished = _lines.Count == 0;
            WasSkipped = false;
        }

        public void Tick(float dt)
        {
            if (IsFinished) return;
            _lineTime += Math.Max(0f, dt);
        }

        /// <summary>Confirmar: completa a linha se ainda está datilografando; senão vai para a próxima. True se terminou agora.</summary>
        public bool Advance()
        {
            if (IsFinished) return false;
            var c = Current;
            if (c != null && !IsLineFullyRevealed)
            {
                _lineTime = c.Text.Length / CharsPerSecond + 0.01f;
                return false;
            }
            Index++;
            _lineTime = 0f;
            if (Index >= _lines.Count) { IsFinished = true; return true; }
            return false;
        }

        /// <summary>Esc: pula o diálogo inteiro. True se terminou agora.</summary>
        public bool Skip()
        {
            if (IsFinished) return false;
            IsFinished = true;
            WasSkipped = true;
            return true;
        }
    }
}
