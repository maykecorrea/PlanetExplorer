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
    /// Relógio Galáctico e Planetário de 24h conectado ao Tempo do Mundo Real (DateTime.Now):
    /// - Sincroniza horas, minutos e segundos com o relógio real de 24h do jogador (e permite offset por fuso horário planetário)
    /// - Calcula Dia e Noite Planetária em ciclo completo de 24h (00:00 -> 23:59)
    /// - Preserva suporte a avanço manual / descanso ("Dormir / Avançar Ciclo") somando offset sobre o relógio real
    /// </summary>
    [Serializable]
    public class GalacticClock
    {
        public const int DaysPerSeason = 15;
        public const int SeasonsPerYear = 4;

        public int Year = 1;
        public Season CurrentSeason = Season.Spring;
        public int Day = 1;
        public int Hour = 6;
        public int Minute = 0;
        public int Second = 0;
        public float SecondsPerGameHour = 12f;

        /// <summary>
        /// Quando verdadeiro (padrão), o relógio 24h do jogo fica conectado em tempo real ao relógio 24h do mundo real.
        /// </summary>
        public bool SyncWithRealWorldClock = true;

        /// <summary>
        /// Offset axial do planeta atual em horas (-12h a +12h) somado à hora real de 24h.
        /// </summary>
        public float PlanetaryTimezoneOffsetHours = 0f;

        /// <summary>
        /// Offset manual acumulado (em horas) caso o jogador use "Dormir / Avançar Ciclo" ou eventos avancem horas.
        /// </summary>
        public double ManualOffsetHours = 0.0;

        /// <summary>
        /// Carimbo de data/hora real do último dia processado (para virar o dia agrícola automaticamente à meia-noite real).
        /// </summary>
        public long LastSyncedRealDayNumber;

        private float _accumulatedSeconds;

        public event Action<int> OnHourPassed;
        public event Action OnDayPassed;
        public event Action<Season> OnSeasonPassed;

        public GalacticClock()
        {
            SyncFromRealWorldTime(DateTime.Now, triggerEvents: false);
        }

        /// <summary>
        /// Fração contínua de 24h (0.0 = 00:00 meia-noite, 0.25 = 06:00 amanhecer, 0.50 = 12:00 meio-dia, 0.75 = 18:00 pôr do sol).
        /// </summary>
        public float NormalizedTimeOfDay => (Hour + Minute / 60f + Second / 3600f) / 24f;

        public int TotalDaysElapsed => ((Year - 1) * SeasonsPerYear + (int)CurrentSeason) * DaysPerSeason + (Day - 1);

        public PlanetaryDayPhase CurrentPhase => GetPhaseForNormalizedTime(NormalizedTimeOfDay);

        public bool IsPlanetaryNight => CurrentPhase == PlanetaryDayPhase.Night;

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
                case PlanetaryDayPhase.Dawn: return "Alvorada Planetária";
                case PlanetaryDayPhase.Day: return "Dia Planetário";
                case PlanetaryDayPhase.Dusk: return "Crepúsculo Planetário";
                default: return "Noite Planetária";
            }
        }

        /// <summary>
        /// Sincroniza o relógio 24h do planeta com um DateTime do mundo real (DateTime.Now).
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
                // 1ª sincronização, ou o relógio real voltou (data do PC alterada): reancora sem avançar dias,
                // senão o dia agrícola ficaria congelado até o calendário real alcançar a data antiga.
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
                // Trocar de fuso (viagem) só reposiciona a hora; não "consome" a virada de dia real — antes a viagem
                // marcava o dia como já sincronizado sem avançar o dia agrícola (a virada era perdida).
                long keepDay = LastSyncedRealDayNumber;
                SyncFromRealWorldTime(referenceRealTime ?? DateTime.Now, triggerEvents: false);
                if (keepDay != 0) LastSyncedRealDayNumber = keepDay;
            }
        }

        public void Tick(float deltaSeconds, bool paused = false)
        {
            if (paused || deltaSeconds <= 0f) return;

            if (SyncWithRealWorldClock)
            {
                SyncFromRealWorldTime(DateTime.Now, triggerEvents: true);
                return;
            }

            _accumulatedSeconds += deltaSeconds;
            float secondsPerMinute = SecondsPerGameHour / 60f;

            while (_accumulatedSeconds >= secondsPerMinute)
            {
                _accumulatedSeconds -= secondsPerMinute;
                AdvanceMinute();
            }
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

        public void SleepToNextMorning()
        {
            // Se estiver conectado ao tempo real, mantém a hora real 24h (ou avança o ciclo agrícola de 24h)
            if (SyncWithRealWorldClock)
            {
                SyncFromRealWorldTime(DateTime.Now, triggerEvents: false);
                AdvanceDayInternal();
                return;
            }

            Hour = 6;
            Minute = 0;
            Second = 0;
            _accumulatedSeconds = 0f;
            AdvanceDayInternal();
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
