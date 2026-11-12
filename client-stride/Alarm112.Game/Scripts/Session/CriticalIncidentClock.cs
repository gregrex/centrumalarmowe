// Engine-free rezerwa SLA dla krytycznych zgloszen (docs/gameplay/09, docs/gameplay/37).
//
// Autorytetem jest serwer: drut round.state niesie juz policzone SLA (IncidentSlaPolicy,
// docs/implementation/52), a GameSessionManager pyta o nie w pierwszej kolejnosci.
// Ten zegar zostaje fallbackiem offline i reconnectu - liczy czas od pierwszego
// zobaczenia otwartego criticala, a prog bierze z drutu, gdy ten go podal.
using System;
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.Session;

public sealed class CriticalIncidentClock
{
    public const int DefaultSlaSeconds = 75;

    private readonly Dictionary<string, DateTime> _openSince = new(StringComparer.OrdinalIgnoreCase);
    private readonly int _slaSeconds;
    private int? _serverSlaSeconds;

    public CriticalIncidentClock(int slaSeconds = DefaultSlaSeconds) =>
        _slaSeconds = slaSeconds < 1 ? DefaultSlaSeconds : slaSeconds;

    /// <summary>Zapamiętuje moment otwarcia criticala; nie-krytyczne zgłoszenia są ignorowane.</summary>
    public void Track(string? incidentId, string? priority, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(incidentId))
        {
            return;
        }

        if (string.Equals(priority, "Critical", StringComparison.OrdinalIgnoreCase))
        {
            _openSince[incidentId] = _openSince.ContainsKey(incidentId) ? _openSince[incidentId] : nowUtc;
        }
        else
        {
            _openSince.Remove(incidentId);
        }
    }

    /// <summary>Zamknięcie zgłoszenia (resolved/failed) kasuje je z zegara.</summary>
    public void Close(string? incidentId)
    {
        if (!string.IsNullOrWhiteSpace(incidentId))
        {
            _openSince.Remove(incidentId);
        }
    }

    public void Reset() => _openSince.Clear();

    /// <summary>Próg SLA podany przez serwer na drucie; null = serwer jeszcze nie policzył progu.</summary>
    public int? ServerSlaSeconds => _serverSlaSeconds;

    /// <summary>Próg faktycznie stosowany: serwer ma pierwszeństwo, potem wartość z konstruktora.</summary>
    public int EffectiveSlaSeconds => _serverSlaSeconds ?? _slaSeconds;

    /// <summary>Przejmuje próg SLA z drutu round.state; wartość &lt; 1 ignorujemy (zostaje ostatnia znana).</summary>
    public void AdoptServerSla(int? slaSeconds) =>
        _serverSlaSeconds = slaSeconds is >= 1 ? slaSeconds : null;

    public int OpenCriticalCount => _openSince.Count;

    /// <summary>Prawda, gdy któryś otwarty critical czeka dłuższy niz prog SLA.</summary>
    public bool IsOverdue(DateTime nowUtc)
    {
        foreach (var since in _openSince.Values)
        {
            if ((nowUtc - since).TotalSeconds >= EffectiveSlaSeconds)
            {
                return true;
            }
        }

        return false;
    }
}
