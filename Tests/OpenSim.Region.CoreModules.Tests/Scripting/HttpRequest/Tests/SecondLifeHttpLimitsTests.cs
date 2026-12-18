/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using System.Text;
using Xunit;
using Nini.Config;
using OpenMetaverse;
using OpenSim.Region.CoreModules.Scripting.LSLHttp;

namespace OpenSim.Region.CoreModules.Scripting.HttpRequest.Tests;

/// <summary>
/// Second Life's HTTP limits ([ScriptsHttpRequestModule] SecondLifeLimits): 25 requests per object and 1000 per owner in
/// 20 s, a 40 s wait once throttled that every refused attempt restarts, a script stopped after five answers of 500 or
/// more in 60 s, and incoming bodies cut to 2048 bytes. All on a test clock.
/// </summary>
public class SecondLifeHttpLimitsTests
{
    private sealed class TestClock : TimeProvider
    {
        private long m_ticks;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => m_ticks;
        public void Advance(double seconds) => m_ticks += (long)(seconds * 1000);
    }

    private readonly TestClock m_clock = new();
    private readonly UUID m_object = UUID.Random();
    private readonly UUID m_owner = UUID.Random();
    private readonly UUID m_script = UUID.Random();

    private SecondLifeHttpLimits Limits(SecondLifeHttpLimitSettings? settings = null) =>
        new(settings ?? new SecondLifeHttpLimitSettings(), m_clock);

    private static int Allowed(SecondLifeHttpLimits limits, UUID obj, UUID owner, int tries)
    {
        int allowed = 0;
        for (int i = 0; i < tries; i++)
            if (limits.TryStartRequest(obj, owner))
                allowed++;
        return allowed;
    }

    [Fact]
    public void TryStartRequest_TwentySixInOneWindow_AllowsTwentyFive()
    {
        var limits = Limits();

        int allowed = Allowed(limits, m_object, m_owner, 26);

        Assert.Equal(25, allowed);
    }

    [Fact]
    public void TryStartRequest_AfterThrottleWithRequestsContinuing_StaysRefused()
    {
        var limits = Limits();
        Allowed(limits, m_object, m_owner, 26);

        // The window has long passed, but the object kept trying every 10 s, so the throttle never cleared.
        bool allowed = false;
        for (int i = 0; i < 6; i++)
        {
            m_clock.Advance(10);
            allowed |= limits.TryStartRequest(m_object, m_owner);
        }

        Assert.False(allowed);
    }

    [Fact]
    public void TryStartRequest_AfterFortySecondsOfSilence_AllowsAgain()
    {
        var limits = Limits();
        Allowed(limits, m_object, m_owner, 26);

        m_clock.Advance(40);
        bool allowed = limits.TryStartRequest(m_object, m_owner);

        Assert.True(allowed);
    }

    [Fact]
    public void TryStartRequest_ThirtyNineSecondsOfSilence_StillRefused()
    {
        var limits = Limits();
        Allowed(limits, m_object, m_owner, 26);

        m_clock.Advance(39);
        bool allowed = limits.TryStartRequest(m_object, m_owner);

        Assert.False(allowed);
    }

    [Fact]
    public void TryStartRequest_SpreadOverTheWindow_NeverThrottles()
    {
        var limits = Limits();

        // One request a second for a minute: never more than 20 in any 20 s.
        int allowed = 0;
        for (int i = 0; i < 60; i++)
        {
            if (limits.TryStartRequest(m_object, m_owner))
                allowed++;
            m_clock.Advance(1);
        }

        Assert.Equal(60, allowed);
    }

    [Fact]
    public void TryStartRequest_OtherObjectsOfTheSameOwner_CountSeparately()
    {
        var limits = Limits();
        Allowed(limits, m_object, m_owner, 26);

        int allowed = Allowed(limits, UUID.Random(), m_owner, 25);

        Assert.Equal(25, allowed);
    }

    [Fact]
    public void TryStartRequest_OwnerCountFull_RefusesEveryObjectOfThatOwner()
    {
        var limits = Limits();
        int allowed = 0;
        for (int i = 0; i < 41; i++)
            allowed += Allowed(limits, UUID.Random(), m_owner, 25);   // 41 objects x 25 = 1025 tries

        bool another = limits.TryStartRequest(UUID.Random(), m_owner);
        bool otherOwner = limits.TryStartRequest(UUID.Random(), UUID.Random());

        Assert.Equal(1000, allowed);
        Assert.False(another);
        Assert.True(otherOwner);
    }

    [Fact]
    public void ScriptStopped_FiveServerErrorsInAMinute_StopsTheScript()
    {
        var limits = Limits();

        for (int i = 0; i < 5; i++)
        {
            limits.RecordAnswer(m_script, 503);
            m_clock.Advance(10);
        }

        Assert.True(limits.ScriptStopped(m_script));
    }

    [Fact]
    public void ScriptStopped_FourServerErrorsOrClientErrors_DoesNotStop()
    {
        var limits = Limits();

        for (int i = 0; i < 4; i++)
            limits.RecordAnswer(m_script, 500);
        for (int i = 0; i < 10; i++)
            limits.RecordAnswer(m_script, 499);

        Assert.False(limits.ScriptStopped(m_script));
    }

    [Fact]
    public void ScriptStopped_FiveErrorsSpreadOverMoreThanAMinute_DoesNotStop()
    {
        var limits = Limits();

        for (int i = 0; i < 5; i++)
        {
            limits.RecordAnswer(m_script, 500);
            m_clock.Advance(16);
        }

        Assert.False(limits.ScriptStopped(m_script));
    }

    [Fact]
    public void ScriptStopped_AfterTheClearingSilence_SendsAgain()
    {
        var limits = Limits();
        for (int i = 0; i < 5; i++)
            limits.RecordAnswer(m_script, 500);

        m_clock.Advance(119);
        bool stillStopped = limits.ScriptStopped(m_script);
        m_clock.Advance(120);
        bool afterSilence = limits.ScriptStopped(m_script);

        Assert.True(stillStopped);
        Assert.False(afterSilence);
    }

    [Fact]
    public void ScriptStopped_OtherScripts_AreNotStopped()
    {
        var limits = Limits();
        for (int i = 0; i < 5; i++)
            limits.RecordAnswer(m_script, 500);

        Assert.False(limits.ScriptStopped(UUID.Random()));
    }

    [Fact]
    public void TryStartRequest_ManyIdleObjects_AreForgotten()
    {
        var limits = Limits();
        for (int i = 0; i < 5000; i++)
            limits.TryStartRequest(UUID.Random(), UUID.Random());

        m_clock.Advance(41);
        for (int i = 0; i < 4096; i++)
            limits.TryStartRequest(m_object, UUID.Random());

        Assert.True(limits.Tracked < 5000, $"still tracking {limits.Tracked}");
    }

    [Fact]
    public void FromConfig_SwitchOff_IsNull()
    {
        var config = new IniConfigSource();
        config.AddConfig("ScriptsHttpRequestModule").Set("SLObjectRequests", "10");

        Assert.Null(SecondLifeHttpLimitSettings.FromConfig(config));
    }

    [Fact]
    public void FromConfig_SwitchOn_ReadsFiguresAndKeepsDefaultsForBadOnes()
    {
        var config = new IniConfigSource();
        IConfig c = config.AddConfig("ScriptsHttpRequestModule");
        c.Set("SecondLifeLimits", "true");
        c.Set("SLObjectRequests", "10");
        c.Set("SLOwnerRequests", "-3");

        SecondLifeHttpLimitSettings? settings = SecondLifeHttpLimitSettings.FromConfig(config);

        Assert.NotNull(settings);
        Assert.Equal(10, settings.ObjectRequests);
        Assert.Equal(1000, settings.OwnerRequests);
        Assert.Equal(2048, settings.IncomingBodyBytes);
    }

    [Fact]
    public void IncomingBody_LongerThanTheLimit_IsCut()
    {
        using var body = new MemoryStream(Encoding.UTF8.GetBytes(new string('a', 3000)));

        string read = IncomingBody.Read(body, 2048);

        Assert.Equal(2048, read.Length);
    }

    [Fact]
    public void IncomingBody_ShorterThanTheLimit_IsWhole()
    {
        using var body = new MemoryStream(Encoding.UTF8.GetBytes("hello"));

        string read = IncomingBody.Read(body, 2048);

        Assert.Equal("hello", read);
    }

    [Fact]
    public void IncomingBody_CutInsideACharacter_LeavesTheCharacterOut()
    {
        // 2047 bytes of 'a' then a 3-byte character: the limit falls inside it.
        byte[] bytes = Encoding.UTF8.GetBytes(new string('a', 2047) + "\u20AC" + "tail");
        using var body = new MemoryStream(bytes);

        string read = IncomingBody.Read(body, 2048);

        Assert.Equal(new string('a', 2047), read);
    }
}
