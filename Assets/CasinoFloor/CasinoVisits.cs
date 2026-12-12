using System.Collections.Generic;
using UnityEngine;

// Every visit has one actor from the south entrance to the exit, including the mirror stop.
internal sealed class CasinoVisits
{
    const string Door = "entrance", Mirror = "device.mirror";
    const float AisleX = 16f;
    static readonly Vector2 entrance = new Vector2(20f, -22.3f);
    readonly CasinoSession session;
    readonly IReadOnlyDictionary<string, CasinoAnchor> nodes;
    readonly System.Random random;
    readonly Visit[] visitors;
    internal SpriteRenderer AtMirror { get; private set; }

    sealed class Visit
    {
        internal int patron = -1;
        internal string from = Door, to = Door;
        internal Vector2 feet = entrance;
        internal readonly Queue<Vector2> path = new Queue<Vector2>();
        internal readonly SpriteRenderer actor;
        internal float wait, stride;
        internal int stops;
        internal Visit(SpriteRenderer renderer, float delay)
        {
            actor = renderer;
            actor.enabled = false;
            wait = delay;
        }
    }

    internal CasinoVisits(CasinoSession session, IReadOnlyDictionary<string, CasinoAnchor> nodes,
        System.Random random, SpriteRenderer[] actors)
    {
        this.session = session;
        this.nodes = nodes;
        this.random = random;
        visitors = new Visit[actors.Length];
        for (int i = 0; i < actors.Length; i++) visitors[i] = new Visit(actors[i], i * 1.65f);
    }

    internal void Inspect(CasinoCrowd crowd, Vector2 point)
    {
        foreach (var v in visitors)
            if (v.patron >= 0 && v.from != Mirror && v.feet.x > 7f && v.feet.x < 33f)
                crowd.Consider(v.actor, v.patron, point);
    }

    internal int AtTable(string id)
    {
        foreach (var v in visitors)
            if (v.patron >= 0 && v.path.Count == 0 && v.from == id) return v.patron;
        return -1;
    }

    internal SpriteRenderer TrackedActor
    {
        get
        {
            foreach (var v in visitors)
                if (v.patron == session.VisitorIndex && session.WishActive) return v.actor;
            return null;
        }
    }

    internal void Tick(float dt, bool readingMirror = false)
    {
        AtMirror = null;
        foreach (var v in visitors)
        {
            if (v.patron < 0)
            {
                v.wait -= dt;
                if (v.wait <= 0f) Spawn(v);
                continue;
            }

            if (v.path.Count > 0)
            {
                Vector2 next = v.path.Peek();
                Vector2 previous = v.feet;
                v.feet = Vector2.MoveTowards(v.feet, next, dt * 2.6f);
                if (previous != v.feet)
                {
                    float rise = CasinoCharacterArt.Walk(v.actor, CasinoCharacterArt.PatronLook(v.patron),
                        v.feet - previous, ref v.stride);
                    CasinoCrowd.Place(v.actor, v.feet, rise);
                }
                if (v.feet != next) continue;
                v.path.Dequeue();
                if (v.path.Count > 0) continue;
                v.from = v.to;
                v.stride = 0f;
                CasinoCrowd.Place(v.actor, v.feet);
                CasinoCharacterArt.Face(v.actor, CasinoCharacterArt.PatronLook(v.patron), Vector2.up);
                if (v.from == Door)
                {
                    v.actor.enabled = false;
                    v.patron = -1;
                    v.wait = random.Next(3, 8);
                    continue;
                }
                v.wait = v.from == Mirror ? 48f : session.VisitSeconds(v.patron, random);
                v.stops++;
            }

            bool current = v.patron == session.VisitorIndex;
            if (current && session.WishActive)
            {
                if (v.from != session.WishTable) Go(v, session.WishTable);
                continue;
            }
            if (session.SeatedPatron == v.patron && session.SeatedTable == v.from) continue;
            if (v.from == Mirror && current)
            {
                AtMirror = v.actor;
                if (readingMirror || (v.wait -= dt) > 0f) continue;
                session.NextVisitor();
                AtMirror = null;
                Go(v, session.FavouriteTable(v.patron));
                continue;
            }
            if (v.from == Mirror) { Go(v, session.FavouriteTable(v.patron)); continue; }
            if ((v.wait -= dt) > 0f) continue;
            if (current) Go(v, Mirror);
            else if (v.stops < 2 && v.from != session.FavouriteTable(v.patron)) Go(v, session.FavouriteTable(v.patron));
            else Go(v, Door);
        }
        session.MirrorOccupied = AtMirror != null;
    }

    void Spawn(Visit v)
    {
        int index = session.VisitorIndex;
        if (System.Array.Exists(visitors, other => other.patron == index)) index = random.Next(CasinoSession.PatronCount);
        while (System.Array.Exists(visitors, other => other.patron == index))
            index = (index + 1) % CasinoSession.PatronCount;
        v.patron = index;
        v.stops = 0;
        v.feet = entrance;
        v.from = Door;
        v.actor.enabled = true;
        CasinoCrowd.Place(v.actor, v.feet);
        CasinoCharacterArt.Face(v.actor, CasinoCharacterArt.PatronLook(index), Vector2.up);
        bool current = index == session.VisitorIndex;
        Go(v, current && session.WishActive ? session.WishTable :
            current && (index == 0 || index == 3) ? Mirror : session.FirstStop(index, random));
    }

    Vector2 Stop(string id, int seat)
    {
        if (id == Door) return entrance;
        Vector2 center = nodes[id].transform.position;
        if (id == Mirror) return center + Vector2.down * 2.05f;
        return center + new Vector2((seat - (visitors.Length - 1) * .5f) * .75f, -1.65f);
    }

    static float Lane(Vector2 stop, string id)
    {
        if (id == Mirror) return -8.86f;
        if (id == Door) return entrance.y;
        return stop.y > -9f ? -5.7f : stop.y > -18f ? -16.85f : -21.3f;
    }

    void Go(Visit v, string destination)
    {
        v.to = destination;
        Vector2 end = Stop(destination, System.Array.IndexOf(visitors, v));
        float sourceLane = Lane(v.feet, v.from), targetLane = Lane(end, destination);
        Vector2 last = v.feet;
        AddPoint(v, ref last, new Vector2(last.x, sourceLane));
        if (sourceLane != targetLane)
        {
            AddPoint(v, ref last, new Vector2(AisleX, sourceLane));
            AddPoint(v, ref last, new Vector2(AisleX, targetLane));
        }
        AddPoint(v, ref last, new Vector2(end.x, targetLane));
        AddPoint(v, ref last, end);
    }

    static void AddPoint(Visit v, ref Vector2 last, Vector2 point)
    {
        if (last != point) v.path.Enqueue(point);
        last = point;
    }
}
