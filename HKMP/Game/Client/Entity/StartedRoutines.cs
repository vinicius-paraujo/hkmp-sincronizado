using System;
using System.Reflection;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Begins again the walking routines the game begins only once, in a behaviour's Start.
/// </summary>
/// <remarks>
/// Switching the original off when another player takes the room over ends every routine running on it, and
/// switching it on again does not run Start a second time: every Tiktik and Crawler of Crossroads_03 and Abyss_12
/// stood still from the first handover on, on every player. A walker whose Start has not run yet is left alone,
/// since Unity still runs it.
/// </remarks>
internal static class StartedRoutines {
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static readonly FieldInfo ClimberPreviousPosition = typeof(Climber).GetField("previousPos", Private);
    private static readonly FieldInfo ClimberPreviousTurn = typeof(Climber).GetField("previousTurnPos", Private);
    private static readonly FieldInfo ClimberClockwise = typeof(Climber).GetField("clockwise", Private);
    private static readonly FieldInfo ClimberDirection = typeof(Climber).GetField("currentDirection", Private);
    private static readonly FieldInfo ClimberTurn = typeof(Climber).GetField("turnRoutine", Private);
    private static readonly MethodInfo ClimberStickToGround = typeof(Climber).GetMethod("StickToGround", Private);

    private static readonly FieldInfo CrawlerVelocity = typeof(Crawler).GetField("velocity", Private);
    private static readonly FieldInfo CrawlerSurface = typeof(Crawler).GetField("type", Private);
    private static readonly FieldInfo CrawlerBody = typeof(Crawler).GetField("body", Private);
    private static readonly FieldInfo CrawlerRecoil = typeof(Crawler).GetField("recoil", Private);

    /// <summary>Begins the walking routine of the original again, heading as its pose says.</summary>
    /// <param name="original">The original, switched on and placed where the previous host left it.</param>
    /// <param name="entity">How the entity is named in the log.</param>
    public static void Resume(GameObject original, string entity) {
        if (original == null || !original.activeInHierarchy) return;

        var climber = original.GetComponent<Climber>();
        if (climber != null && climber.enabled && ResumeClimber(climber)) {
            Logger.Info($"  Entity {entity} walks again as a Tiktik, heading {ClimberDirection.GetValue(climber)}");
        }

        var crawler = original.GetComponent<Crawler>();
        if (crawler != null && crawler.enabled && ResumeCrawler(crawler)) {
            Logger.Info($"  Entity {entity} walks again as a Crawler, on its {CrawlerSurface.GetValue(crawler)}");
        }
    }

    private static bool ResumeClimber(Climber climber) {
        // Start records the position before it begins to walk; a Tiktik that has not started is still at zero.
        if ((Vector2) ClimberPreviousPosition.GetValue(climber) == Vector2.zero) return false;

        climber.StopAllCoroutines();
        ClimberTurn.SetValue(climber, null);
        var transform = climber.transform;
        transform.SetRotation2D(WalkHeading.NearestQuarterTurn(transform.eulerAngles.z));
        ClimberStickToGround.Invoke(climber, null);

        var clockwise = WalkHeading.ClimberClockwise(transform.localScale.x, climber.startRight);
        var direction = WalkHeading.ClimberDirectionOf(transform.eulerAngles.z, clockwise);
        ClimberClockwise.SetValue(climber, clockwise);
        ClimberDirection.SetValue(climber, Enum.ToObject(ClimberDirection.FieldType, (int) direction));
        // The walk holds the body back to the last position it recorded, which is where this client left it.
        Vector2 position = transform.position;
        ClimberPreviousPosition.SetValue(climber, position);
        ClimberPreviousTurn.SetValue(climber, position);
        climber.StartCoroutine("Walk");
        return true;
    }

    private static bool ResumeCrawler(Crawler crawler) {
        // Start sets the walking velocity from the speed; a Crawler that has not started has none yet.
        if ((Vector2) CrawlerVelocity.GetValue(crawler) == Vector2.zero) return false;

        crawler.StopAllCoroutines();
        var transform = crawler.transform;
        var surface = WalkHeading.CrawlerSurfaceOf(transform.eulerAngles.z, transform.localScale.y);
        var (x, y) = WalkHeading.CrawlerVelocity(transform.eulerAngles.z, transform.localScale.x, crawler.speed);
        CrawlerSurface.SetValue(crawler, Enum.ToObject(CrawlerSurface.FieldType, (int) surface));
        CrawlerVelocity.SetValue(crawler, new Vector2(x, y));

        // As Start sets them for the surface; the handover gave the body the previous host's gravity instead.
        var onFloor = surface == WalkHeading.CrawlerSurface.Floor;
        if (CrawlerBody.GetValue(crawler) is Rigidbody2D body) body.gravityScale = onFloor ? 1f : 0f;
        if (CrawlerRecoil.GetValue(crawler) is Recoil recoil) recoil.freezeInPlace = !onFloor;
        crawler.StartCoroutine("Walk");
        return true;
    }
}
