using System;
using System.Collections.Generic;
using UnityEngine;
using Look = CasinoCharacterArt.Look;

internal sealed class CasinoCrowd
{
    // Routes stay in aisles and on the two sidewalks. Ambient actors do not take map input.
    static readonly Vector2[][] floorRoutes =
    {
        new[] { new Vector2(8.7f, -5.6f), new Vector2(15.7f, -5.6f), new Vector2(15.7f, -1.6f), new Vector2(8.7f, -1.6f) },
        new[] { new Vector2(24.2f, -6.4f), new Vector2(31.4f, -6.4f), new Vector2(31.4f, -1.7f), new Vector2(24.2f, -1.7f) },
        new[] { new Vector2(8.7f, -10.9f), new Vector2(15.9f, -10.9f), new Vector2(15.9f, -16.5f), new Vector2(8.7f, -16.5f) },
        new[] { new Vector2(24.1f, -16.85f), new Vector2(31.25f, -16.85f), new Vector2(31.25f, -21.1f), new Vector2(24.1f, -21.1f) },
    };
    static readonly Vector2[][] streetRoutes =
    {
        new[] { new Vector2(1.4f, 1.1f), new Vector2(6.7f, 1.1f), new Vector2(6.7f, 2.15f), new Vector2(1.4f, 2.15f) },
        new[] { new Vector2(14.5f, 1.1f), new Vector2(37.8f, 1.1f), new Vector2(37.8f, 2.15f), new Vector2(14.5f, 2.15f) },
        new[] { new Vector2(3.9f, 6.8f), new Vector2(35.5f, 6.8f), new Vector2(35.5f, 7.3f), new Vector2(3.9f, 7.3f) },
    };
    static readonly Look[] floorLooks =
    {
        Look.OfficeClerk, Look.HoodieVisitor, Look.GreyHairedVisitor, Look.CorporateAide, Look.NeonHair,
        Look.CyberMechanic, Look.CorporateGuest, Look.PinkPunk, Look.TechHoodie, Look.RedJacket, Look.BandanaGuest
    };
    static readonly Look[] streetLooks =
    {
        Look.Courier, Look.MarketCook, Look.StreetRegular, Look.RedJacket, Look.GreyHairedVisitor
    };

    readonly System.Random random = new System.Random(Guid.NewGuid().GetHashCode());
    readonly List<Walker> walkers = new List<Walker>(7);

    internal CasinoCrowd(Transform host, IReadOnlyDictionary<string, CasinoAnchor> nodes)
    {
        var material = nodes["npc.guest1"].GetComponent<SpriteRenderer>().sharedMaterial;
        SetStationary(nodes["npc.ichiro"], Look.Ichiro);
        SetStationary(nodes["npc.guard1"], Look.HelmetGuard);
        SetStationary(nodes["npc.guard2"], Look.HelmetGuard);

        var positions = PickUnique(floorLooks);
        int floorCount = random.Next(3, 5);
        for (int i = 0; i < floorCount; i++)
        {
            var renderer = i < 3 ? nodes[$"npc.guest{i + 1}"].GetComponent<SpriteRenderer>()
                : MakeActor(host, material, "Casino passerby");
            walkers.Add(new Walker(renderer, floorRoutes[i], positions[i], random));
        }

        positions = PickUnique(streetLooks);
        int streetCount = random.Next(2, 4);
        for (int i = 0; i < streetCount; i++)
            walkers.Add(new Walker(MakeActor(host, material, $"Black Market passerby {i + 1}"),
                streetRoutes[i], positions[i], random));

        var dealerPosition = nodes["table.poker"].dealerPosition;
        if (dealerPosition)
        {
            var dealer = MakeActor(host, material, "Casino dealer");
            CasinoCharacterArt.Face(dealer, Look.CasinoDealer, Vector2.up);
            Place(dealer, (Vector2)dealerPosition.position + Vector2.down * .48f);
        }
    }

    internal void Tick(float dt)
    {
        foreach (var walker in walkers) walker.Tick(dt);
    }

    Look[] PickUnique(Look[] pool)
    {
        var picks = (Look[])pool.Clone();
        for (int i = picks.Length - 1; i > 0; i--)
        {
            int other = random.Next(i + 1);
            var value = picks[i];
            picks[i] = picks[other];
            picks[other] = value;
        }
        return picks;
    }

    static SpriteRenderer MakeActor(Transform host, Material material, string name)
    {
        var actor = new GameObject(name, typeof(SpriteRenderer));
        actor.transform.SetParent(host, false);
        var renderer = actor.GetComponent<SpriteRenderer>();
        renderer.sharedMaterial = material;
        return renderer;
    }

    static void SetStationary(CasinoAnchor anchor, Look look)
    {
        var renderer = anchor.GetComponent<SpriteRenderer>();
        Vector2 feet = new Vector2(anchor.transform.position.x, renderer.bounds.min.y);
        CasinoCharacterArt.Face(renderer, look, Vector2.down);
        Place(renderer, feet);
    }

    internal static void Place(SpriteRenderer renderer, Vector2 feet, float rise = 0f)
    {
        renderer.transform.position = new Vector3(Mathf.Round(feet.x * 24f) / 24f,
            Mathf.Round((feet.y + rise) * 24f) / 24f, renderer.transform.position.z);
        renderer.sortingOrder = Mathf.RoundToInt((-feet.y + .45f) * 24f);
    }

    sealed class Walker
    {
        readonly SpriteRenderer renderer;
        readonly Vector2[] route;
        readonly Look look;
        readonly System.Random random;
        readonly float speed;
        Vector2 position;
        int destination, direction;
        float rest, gait;

        internal Walker(SpriteRenderer renderer, Vector2[] route, Look look, System.Random random)
        {
            this.renderer = renderer;
            this.route = route;
            this.look = look;
            this.random = random;
            speed = 1.05f + (float)random.NextDouble() * .55f;
            int start = random.Next(route.Length);
            direction = random.Next(2) == 0 ? 1 : -1;
            destination = (start + route.Length + direction) % route.Length;
            position = Vector2.Lerp(route[start], route[destination], (float)random.NextDouble());
            CasinoCharacterArt.Face(renderer, look, route[destination] - position);
            Place(renderer, position);
        }

        internal void Tick(float dt)
        {
            if (rest > 0f)
            {
                rest -= dt;
                return;
            }

            Vector2 target = route[destination];
            CasinoCharacterArt.Face(renderer, look, target - position);
            position = Vector2.MoveTowards(position, target, speed * dt);
            if (position == target)
            {
                if (random.NextDouble() < .22) direction = -direction;
                destination = (destination + route.Length + direction) % route.Length;
                rest = .35f + (float)random.NextDouble() * 1.7f;
                gait = 0f;
            }
            else gait += dt * 17f;
            Place(renderer, position, Mathf.Abs(Mathf.Sin(gait)) * .065f);
        }
    }
}
