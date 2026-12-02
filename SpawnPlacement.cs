using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TldItemSpawner;

internal sealed class SpawnPlacement
{
    private const float Spacing = 0.45f;
    private static readonly List<(int Side, int Forward)> Points = BuildPoints();
    private readonly List<(Vector3 Position, float Radius)> placed = new();
    private readonly Vector3 origin;
    private readonly Vector3 forward;
    private readonly Vector3 side;
    private readonly int floorLayers;

    internal SpawnPlacement(Transform player)
    {
        origin = player.position;
        var camera = GameManager.GetMainCamera();
        Vector3 direction = camera != null ? camera.transform.forward : player.forward;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f)
        {
            direction = player.forward;
            direction.y = 0f;
        }
        forward = direction.sqrMagnitude > 0.01f ? direction.normalized : Vector3.forward;
        side = new Vector3(forward.z, 0f, -forward.x);
        floorLayers = PlayerManager.GetLayerMaskForPlacementPosition();
    }

    internal bool TryFind(float radius, out Vector3 position)
    {
        foreach (var (x, z) in Points)
        {
            Vector3 offset = (forward * z + side * x) * Spacing;
            if (offset.sqrMagnitude < MathF.Pow(radius + 0.35f, 2))
                continue;
            Vector3 candidate = origin + offset;
            bool occupied = false;
            foreach (var other in placed)
            {
                float dx = other.Position.x - candidate.x;
                float dz = other.Position.z - candidate.z;
                float clearance = radius + other.Radius + 0.04f;
                if (dx * dx + dz * dz < clearance * clearance)
                {
                    occupied = true;
                    break;
                }
            }
            if (occupied || !Physics.Raycast(candidate + Vector3.up * 1.4f, Vector3.down, out var floor,
                2.6f, floorLayers, QueryTriggerInteraction.Ignore) || floor.normal.y < 0.55f)
                continue;

            // Keep each placement in reach and on the player's side of walls.
            if (Physics.Linecast(origin + Vector3.up * 1.05f, floor.point + Vector3.up * 0.28f,
                floorLayers, QueryTriggerInteraction.Ignore))
                continue;
            if (Physics.CheckSphere(floor.point + Vector3.up * (radius + 0.07f), radius,
                floorLayers, QueryTriggerInteraction.Ignore))
                continue;

            position = floor.point + Vector3.up * 0.05f;
            return true;
        }

        position = default;
        return false;
    }

    internal void Reserve(Vector3 position, float radius) => placed.Add((position, radius));

    internal static float Radius(GameObject instance)
    {
        float radius = 0.18f;
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
        {
            if (renderer == null || !renderer.enabled)
                continue;
            var extent = renderer.bounds.extents;
            radius = MathF.Max(radius, MathF.Sqrt(extent.x * extent.x + extent.z * extent.z));
        }
        return Math.Clamp(radius, 0.18f, 2.5f);
    }

    private static List<(int Side, int Forward)> BuildPoints()
    {
        var result = new List<(int, int)>();
        for (int ring = 1; ring <= 9; ring++)
        {
            result.Add((0, ring));
            for (int x = 1; x <= ring; x++)
            {
                result.Add((x, ring));
                result.Add((-x, ring));
            }
            for (int z = ring - 1; z >= -ring; z--)
            {
                result.Add((ring, z));
                result.Add((-ring, z));
            }
            for (int x = -ring + 1; x < ring; x++)
                result.Add((x, -ring));
        }
        return result;
    }
}
