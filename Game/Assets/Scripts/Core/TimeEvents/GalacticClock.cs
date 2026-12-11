using System;

namespace PlanetDiscover.Core.TimeEvents
{
    public enum Season
    {
        Spring = 0,
        Summer = 1,
        Autumn = 2,
        Winter = 3
    }

    public enum PlanetaryDayPhase
    {
        Dawn = 0,      // Alvorada (05:00 – 07:59)
        Day = 1,       // Dia Solar (08:00 – 16:59)
        Dusk = 2,      // Crepúsculo (17:00 – 19:29)
        Night = 3      // Noite Planetária (19:30 – 04:59)
    }

    /// <summary>
    /// Relógio Cósmico de 24h baseado no Sol Central Cósmico:
    /// - Controla a Data Cósmica (Ano / Dia Cósmico) e a Hora Cósmica (00:00 -> 23:59)
    /// - A cada 24h muda o ciclo diário (rotação da Loja do Anão, plantio, missões diárias)
    /// - Dormir consome exatamente 12h do Sol Central Cósmico
    /// - Mantém suporte opcional a sincronização com relógio real caso explicitamente habilitada
    /// </summary>
    [Serializable]
    public class GalacticClock
    {
        public const string CosmicAnchorName = "Sol Central Cósmico";
        public const int DaysPerSeason = 15;
        public const int SeasonsPerYear = 4;
        public const int DefaultSleepHours = 12;
        public const int ShopRotationHours = 24;

        public int Year = 1;
        public Season CurrentSeason = Season.Spring;
        public int Day = 1;
        public int Hour = 6;
        public int Minute = 0;
        public int Second = 0;
        /// <summary>Segundos reais por 1 hora cósmica do Sol Central (45s = 1 dia cósmico de 24h a cada 18 min reais).</summary>
        public float SecondsPerGameHour = 45f;

        /// <summary>
        /// Falso por padrão: o tempo corre de forma contínua pelo Sol Central Cósmico,
        /// permitindo que dormir consuma exatamente 12h e rotações de 24h avancem no ritmo do jogo.
        /// </summary>
        public bool SyncWithRealWorldClock = false;

        /// <summary>
        /// Offset axial do planeta atual em horas (-12h a +12h).
        /// </summary>
        public float PlanetaryTimezoneOffsetHours = 0f;

        /// <summary>
        /// Offset manual acumulado (em horas) quando o jogador dorme (12h) ou eventos avançam horas.
        /// </summary>
        public double ManualOffsetHours = 0.0;

        /// <summary>
        /// Carimbo de data/hora real do último dia processado (apenas quando SyncWithRealWorldClock == true).
        /// </summary>
        public long LastSyncedRealDayNumber;

        private float _accumulatedSeconds;

        public event Action<int> OnHourPassed;
        public event Action OnDayPassed;
        public event Action<Season> OnSeasonPassed;

        public GalacticClock()
        {
            Year = 1;
            CurrentSeason = Season.Spring;
            Day = 1;
            Hour = 6;
            Minute = 0;
            Second = 0;
            if (SyncWithRealWorldClock)
                SyncFromRealWorldTime(DateTime.Now, triggerEvents: false);
        }

        /// <summary>
        /// Fração contínua de 24h (0.0 = 00:00 meia-noite, 0.25 = 06:00 amanhecer, 0.50 = 12:00 meio-dia, 0.75 = 18:00 pôr do sol).
        /// </summary>
        public float NormalizedTimeOfDay => (Hour + Minute / 60f + Second / 3600f) / 24f;

        public int TotalDaysElapsed => ((Year - 1) * SeasonsPerYear + (int)CurrentSeason) * DaysPerSeason + (Day - 1);

        /// <summary>Dia Cósmico contínuo (1-based) a partir da fundação do Sol Central Cósmico.</summary>
        public int CosmicCycleDay => TotalDaysElapsed + 1;

        /// <summary>Horas cósmicas restantes até a próxima virada de 24h (00:00) do Sol Central Cósmico.</summary>
        public int HoursUntilNext24hRotation => Math.Max(1, ShopRotationHours - Math.Clamp(Hour, 0, 23));

        /// <summary>Total contínuo de horas cósmicas decorridas desde o Dia 1 00:00.</summary>
        public double TotalCosmicHoursElapsed => TotalDaysElapsed * 24.0 + Hour + Minute / 60.0 + Second / 3600.0;

        public PlanetaryDayPhase CurrentPhase => GetPhaseForNormalizedTime(NormalizedTimeOfDay);

        public bool IsPlanetaryNight => CurrentPhase == PlanetaryDayPhase.Night;

        public string FormatCosmicDateShort() => $"A{Math.Max(1, Year)}·D{Math.Max(1, CosmicCycleDay):00}";

        public string FormatCosmicTimeShort() => $"{Math.Clamp(Hour, 0, 23):00}:{Math.Clamp(Minute, 0, 59):00}";

        /// <summary>Texto compacto para exibir ao lado do nome do herói no HUD (Sol Central Cósmico · Data e Hora).</summary>
        public string FormatCosmicDateAndTimeCompact() =>
            $"☀ Sol Central · {FormatCosmicDateShort()} · {FormatCosmicTimeShort()}";

        /// <summary>Versão ainda mais curta caso o cartão esteja estreito.</summary>
        public string FormatCosmicDateAndTimeBadge() =>
            $"☀ {FormatCosmicDateShort()} · {FormatCosmicTimeShort()}";

        /// <summary>Descrição completa para tooltips e cabeçalhos de lojas/diários.</summary>
        public string FormatCosmicFullSummary() =>
            $"{CosmicAnchorName} · Ano {Math.Max(1, Year)} · Dia {Math.Max(1, CosmicCycleDay):00} · {FormatCosmicTimeShort()} ({GetPhaseDisplayName(CurrentPhase)})";

        public static PlanetaryDayPhase GetPhaseForNormalizedTime(float normalized24h)
        {
            float hours = ((normalized24h % 1f) + 1f) % 1f * 24f;
            if (hours >= 5.0f && hours < 8.0f) return PlanetaryDayPhase.Dawn;
            if (hours >= 8.0f && hours < 17.0f) return PlanetaryDayPhase.Dusk - 1; // Day
            if (hours >= 17.0f && hours < 19.5f) return PlanetaryDayPhase.Dusk;
            return PlanetaryDayPhase.Night;
        }

        public static string GetPhaseDisplayName(PlanetaryDayPhase phase)
        {
            switch (phase)
            {
                case PlanetaryDayPhase.Dawn: return "Alvorada do Sol Central";
                case PlanetaryDayPhase.Day: return "Dia Solar Cósmico";
                case PlanetaryDayPhase.Dusk: return "Crepúsculo Cósmico";
                default: return "Noite Estelar";
            }
        }

        /// <summary>
        /// Sincroniza o relógio 24h do planeta com um DateTime do mundo real (opcional).
        /// </summary>
        public void SyncFromRealWorldTime(DateTime realLocalTime, bool triggerEvents = true)
        {
            double totalOffsetMinutes = (PlanetaryTimezoneOffsetHours + ManualOffsetHours) * 60.0;
            DateTime planetTime = realLocalTime.AddMinutes(totalOffsetMinutes);

            int newHour = planetTime.Hour;
            int newMinute = planetTime.Minute;
            int newSecond = planetTime.Second;

            long currentRealDayNum = realLocalTime.Ticks / TimeSpan.TicksPerDay;
            if (LastSyncedRealDayNumber == 0 || currentRealDayNum < LastSyncedRealDayNumber)
            {
                LastSyncedRealDayNumber = currentRealDayNum;
            }
            else if (currentRealDayNum > LastSyncedRealDayNumber)
            {
                long daysDelta = Math.Min(30, currentRealDayNum - LastSyncedRealDayNumber);
                LastSyncedRealDayNumber = currentRealDayNum;
                if (triggerEvents)
                {
                    for (int d = 0; d < daysDelta; d++)
                        AdvanceDayInternal();
                }
            }

            int prevHour = Hour;
            Hour = Math.Clamp(newHour, 0, 23);
            Minute = Math.Clamp(newMinute, 0, 59);
            Second = Math.Clamp(newSecond, 0, 59);

            if (triggerEvents && Hour != prevHour)
            {
                OnHourPassed?.Invoke(Hour);
            }
        }

        public void SetPlanetaryTimezone(float offsetHours, DateTime? referenceRealTime = null)
        {
            PlanetaryTimezoneOffsetHours = offsetHours;
            if (SyncWithRealWorldClock)
            {
                long keepDay = LastSyncedRealDayNumber;
                SyncFromRealWorldTime(referenceRealTime ?? DateTime.Now, triggerEvents: false);
                if (keepDay != 0) LastSyncedRealDayNumber = keepDay;
            }
        }

        public void Tick(float deltaSeconds, bool paused = false)
        {
            TickAndGetElapsedHours(deltaSeconds, paused);
        }

        /// <summary>
        /// Avança o relógio do Sol Central Cósmico e retorna a quantidade exata de horas cósmicas decorridas neste quadro.
        /// </summary>
        public float TickAndGetElapsedHours(float deltaSeconds, bool paused = false)
        {
            if (paused || deltaSeconds <= 0f) return 0f;

            float secPerHour = SecondsPerGameHour > 1f ? SecondsPerGameHour : 45f;
            if (SyncWithRealWorldClock)
            {
                SyncFromRealWorldTime(DateTime.Now, triggerEvents: true);
                return deltaSeconds / secPerHour;
            }

            _accumulatedSeconds += deltaSeconds;
            float secondsPerMinute = secPerHour / 60f;

            while (_accumulatedSeconds >= secondsPerMinute)
            {
                _accumulatedSeconds -= secondsPerMinute;
                AdvanceMinute();
            }
            return deltaSeconds / secPerHour;
        }

        public void AdvanceHours(int hours)
        {
            if (hours <= 0) return;
            ManualOffsetHours += hours;

            for (int i = 0; i < hours; i++)
            {
                Hour++;
                if (Hour >= 24)
                {
                    Hour = 0;
                    AdvanceDayInternal();
                }
                OnHourPassed?.Invoke(Hour);
            }
        }

        /// <summary>
        /// Dormir consome 12 horas cósmicas do Sol Central (regra oficial).
        /// Retorna quantas viradas de dia (24h) ocorreram durante o sono.
        /// </summary>
        public int SleepHours(int hours = DefaultSleepHours)
        {
            int clamped = Math.Max(1, hours);
            int daysBefore = TotalDaysElapsed;
            AdvanceHours(clamped);
            return Math.Max(0, TotalDaysElapsed - daysBefore);
        }

        public void SleepToNextMorning()
        {
            // Regra oficial: dormir sempre consome exatamente 12h do Sol Central Cósmico!
            SleepHours(DefaultSleepHours);
        }

        private void AdvanceMinute()
        {
            Minute++;
            if (Minute < 60) return;

            Minute = 0;
            Hour++;
            if (Hour >= 24)
            {
                Hour = 0;
                AdvanceDayInternal();
            }
            OnHourPassed?.Invoke(Hour);
        }

        private void AdvanceDayInternal()
        {
            Day++;
            if (Day > DaysPerSeason)
            {
                Day = 1;
                int nextSeason = ((int)CurrentSeason + 1) % SeasonsPerYear;
                CurrentSeason = (Season)nextSeason;
                if (CurrentSeason == Season.Spring)
                    Year++;
                OnSeasonPassed?.Invoke(CurrentSeason);
            }
            OnDayPassed?.Invoke();
        }
    }
}
