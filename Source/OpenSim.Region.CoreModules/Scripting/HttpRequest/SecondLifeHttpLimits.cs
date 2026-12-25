/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using Nini.Config;
using OpenMetaverse;

namespace OpenSim.Region.CoreModules.Scripting.HttpRequest;

/// <summary>
/// The figures for <see cref="SecondLifeHttpLimits"/>, read from [ScriptsHttpRequestModule]. The defaults are Second
/// Life's as its llHTTPRequest and LSL HTTP server pages give them (December 2026).
/// </summary>
public sealed record SecondLifeHttpLimitSettings
{
    /// <summary>Requests one object (a whole linkset; all of one group's objects together) may start per window.</summary>
    public int ObjectRequests { get; init; } = 25;

    /// <summary>Requests one owner's objects in this region may start per window.</summary>
    public int OwnerRequests { get; init; } = 1000;

    /// <summary>The window, in seconds, both request counts are over.</summary>
    public double WindowSeconds { get; init; } = 20;

    /// <summary>
    /// Once throttled, the seconds without any request before an object or owner may send again. Second Life: "at least
    /// twice the throttle interval", usually 40 s. Each refused attempt starts the wait again.
    /// </summary>
    public double ClearAfterSeconds { get; init; } = 40;

    /// <summary>Answers of 500 or more that stop a script sending.</summary>
    public int ScriptErrors { get; init; } = 5;

    /// <summary>The window, in seconds, the error count is over.</summary>
    public double ErrorWindowSeconds { get; init; } = 60;

    /// <summary>
    /// Seconds without a request before an error-throttled script may send again. Second Life does not give this
    /// figure; twice the error window follows its general rule for clearing a throttle.
    /// </summary>
    public double ErrorClearAfterSeconds { get; init; } = 120;

    /// <summary>The largest body, in bytes, an incoming request to a script's URL delivers; the rest is cut off.</summary>
    public int IncomingBodyBytes { get; init; } = 2048;

    /// <summary>Incoming requests one URL may have waiting for the script's answer; more are answered 503.</summary>
    public int IncomingWaiting { get; init; } = 64;

    /// <summary>
    /// The settings when [ScriptsHttpRequestModule] SecondLifeLimits is true, or null when it is off (the default:
    /// the region keeps OpenSimulator's own throttle). A figure that is not a positive number keeps its default.
    /// </summary>
    public static SecondLifeHttpLimitSettings? FromConfig(IConfigSource config)
    {
        IConfig? c = config.Configs["ScriptsHttpRequestModule"];
        if (c is null || !c.GetBoolean("SecondLifeLimits", false))
            return null;

        SecondLifeHttpLimitSettings d = new();
        return new SecondLifeHttpLimitSettings
        {
            ObjectRequests = Positive(c.GetInt("SLObjectRequests", d.ObjectRequests), d.ObjectRequests),
            OwnerRequests = Positive(c.GetInt("SLOwnerRequests", d.OwnerRequests), d.OwnerRequests),
            WindowSeconds = Positive(c.GetDouble("SLWindowSeconds", d.WindowSeconds), d.WindowSeconds),
            ClearAfterSeconds = Positive(c.GetDouble("SLClearAfterSeconds", d.ClearAfterSeconds), d.ClearAfterSeconds),
            ScriptErrors = Positive(c.GetInt("SLScriptErrors", d.ScriptErrors), d.ScriptErrors),
            ErrorWindowSeconds = Positive(c.GetDouble("SLErrorWindowSeconds", d.ErrorWindowSeconds), d.ErrorWindowSeconds),
            ErrorClearAfterSeconds = Positive(c.GetDouble("SLErrorClearAfterSeconds", d.ErrorClearAfterSeconds), d.ErrorClearAfterSeconds),
            IncomingBodyBytes = Positive(c.GetInt("SLIncomingBodyBytes", d.IncomingBodyBytes), d.IncomingBodyBytes),
            IncomingWaiting = Positive(c.GetInt("SLIncomingWaiting", d.IncomingWaiting), d.IncomingWaiting),
        };
    }

    private static int Positive(int value, int fallback) => value > 0 ? value : fallback;
    private static double Positive(double value, double fallback) => value > 0 && double.IsFinite(value) ? value : fallback;
}

/// <summary>
/// Second Life's limits on scripts' outgoing HTTP requests, for a region that should behave like one of Second Life's
/// (a test grid for scripts that will run there): a count per object and per owner over a sliding window, a wait
/// after a throttle that restarts with every refused attempt, and a per-script stop after too many 5xx answers.
/// One instance per region, as in Second Life the owner count is per region. Thread-safe.
/// </summary>
public sealed class SecondLifeHttpLimits(SecondLifeHttpLimitSettings settings, TimeProvider clock)
{
    private sealed class Window
    {
        public readonly Queue<long> Times = new();
        public long BlockedSince = -1;
        public long LastAttempt;
    }

    private readonly Dictionary<UUID, Window> m_objects = new();
    private readonly Dictionary<UUID, Window> m_owners = new();
    private readonly Dictionary<UUID, Window> m_scriptErrors = new();
    private readonly object m_lock = new();
    private int m_callsSincePrune;

    // How many requests pass between sweeps that drop idle objects and owners, so the maps stay the size of the
    // region's busy objects rather than of every object that ever sent.
    private const int PruneEvery = 4096;

    public SecondLifeHttpLimitSettings Settings => settings;

    /// <summary>
    /// Whether an object may start a request now, counting it if so. The object is throttled while its own count or
    /// its owner's is full, and stays throttled until no request has been tried for ClearAfterSeconds.
    /// </summary>
    public bool TryStartRequest(UUID objectKey, UUID ownerKey)
    {
        long now = clock.GetTimestamp();
        lock (m_lock)
        {
            // Every attempt counts towards the sweep, refused ones too, so a region full of throttled objects still
            // forgets the idle ones.
            if (++m_callsSincePrune >= PruneEvery)
            {
                m_callsSincePrune = 0;
                Prune(m_objects, now);
                Prune(m_owners, now);
            }

            Window obj = Get(m_objects, objectKey);
            Window owner = Get(m_owners, ownerKey);

            bool objBlocked = StillBlocked(obj, now);
            bool ownerBlocked = StillBlocked(owner, now);
            obj.LastAttempt = now;
            owner.LastAttempt = now;
            if (objBlocked || ownerBlocked)
                return false;

            Trim(obj.Times, now, settings.WindowSeconds);
            Trim(owner.Times, now, settings.WindowSeconds);
            if (obj.Times.Count >= settings.ObjectRequests)
            {
                obj.BlockedSince = now;
                return false;
            }
            if (owner.Times.Count >= settings.OwnerRequests)
            {
                owner.BlockedSince = now;
                return false;
            }

            obj.Times.Enqueue(now);
            owner.Times.Enqueue(now);
            return true;
        }
    }

    /// <summary>
    /// Whether a script is stopped from sending for its 5xx answers. A stopped script stays stopped until it has tried
    /// nothing for ErrorClearAfterSeconds; each refused attempt starts that wait again.
    /// </summary>
    public bool ScriptStopped(UUID itemId)
    {
        long now = clock.GetTimestamp();
        lock (m_lock)
        {
            if (!m_scriptErrors.TryGetValue(itemId, out Window? w) || w.BlockedSince < 0)
                return false;

            if (Seconds(now - w.LastAttempt) >= settings.ErrorClearAfterSeconds)
            {
                m_scriptErrors.Remove(itemId);
                return false;
            }
            w.LastAttempt = now;
            return true;
        }
    }

    /// <summary>Counts a finished request's status against its script; 500 and above count.</summary>
    public void RecordAnswer(UUID itemId, int status)
    {
        if (status < 500)
            return;
        long now = clock.GetTimestamp();
        lock (m_lock)
        {
            Window w = Get(m_scriptErrors, itemId);
            Trim(w.Times, now, settings.ErrorWindowSeconds);
            w.Times.Enqueue(now);
            if (w.Times.Count >= settings.ScriptErrors && w.BlockedSince < 0)
            {
                w.BlockedSince = now;
                w.LastAttempt = now;
            }
        }
    }

    /// <summary>Forgets a script, when it is removed or reset.</summary>
    public void ForgetScript(UUID itemId)
    {
        lock (m_lock)
            m_scriptErrors.Remove(itemId);
    }

    private bool StillBlocked(Window w, long now)
    {
        if (w.BlockedSince < 0)
            return false;
        if (Seconds(now - w.LastAttempt) >= settings.ClearAfterSeconds)
        {
            w.BlockedSince = -1;
            w.Times.Clear();
            return false;
        }
        return true;
    }

    private void Trim(Queue<long> times, long now, double windowSeconds)
    {
        while (times.Count > 0 && Seconds(now - times.Peek()) >= windowSeconds)
            times.Dequeue();
    }

    // Drops entries with nothing left to remember: no request inside the window and no throttle still running.
    private void Prune(Dictionary<UUID, Window> map, long now)
    {
        double idle = Math.Max(settings.WindowSeconds, settings.ClearAfterSeconds);
        List<UUID> stale = [];
        foreach (KeyValuePair<UUID, Window> e in map)
        {
            if (Seconds(now - e.Value.LastAttempt) >= idle)
                stale.Add(e.Key);
        }
        foreach (UUID key in stale)
            map.Remove(key);
    }

    /// <summary>How many objects and owners are being counted; for tests and the console.</summary>
    public int Tracked
    {
        get
        {
            lock (m_lock)
                return m_objects.Count + m_owners.Count;
        }
    }

    private double Seconds(long ticks) => (double)ticks / clock.TimestampFrequency;

    private static Window Get(Dictionary<UUID, Window> map, UUID key)
    {
        if (!map.TryGetValue(key, out Window? w))
        {
            w = new Window();
            map[key] = w;
        }
        return w;
    }
}
