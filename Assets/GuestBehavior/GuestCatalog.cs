using System;
using System.Collections.Generic;

namespace CyberCasino.GuestBehavior
{
    // Public fields let the engine deserialize the catalog with JsonUtility.
    [Serializable]
    public sealed class GuestCatalogData
    {
        public Identity[] identities;
        public string[] names;
        public Relationship[] relationships;

        [Serializable]
        public sealed class Identity
        {
            public int id;
            public string name;
            public int startingChips;
            public string[] traits;
            public string[] introductions;
        }

        [Serializable]
        public sealed class Relationship
        {
            public Member[] members;

            [Serializable]
            public sealed class Member
            {
                public string name;
                public string introductionSuffix;
            }
        }
    }

    public sealed class GuestCatalog
    {
        private readonly Identity[] identities;
        private readonly string[] names;
        private readonly Dictionary<string, string> introductionSuffixes =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public GuestCatalog(GuestCatalogData data)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));
            if (data.identities == null || data.identities.Length == 0 ||
                data.names == null || data.names.Length == 0 || data.relationships == null)
                throw new ArgumentException("Provide identities, names and relationships.", nameof(data));

            identities = new Identity[data.identities.Length];
            var identityIds = new HashSet<int>();
            for (int i = 0; i < identities.Length; i++)
            {
                var entry = data.identities[i];
                if (entry == null || entry.id <= 0 || !identityIds.Add(entry.id) ||
                    string.IsNullOrWhiteSpace(entry.name) ||
                    (entry.startingChips != 400 && entry.startingChips != 700 && entry.startingChips != 1000) ||
                    entry.traits == null || entry.traits.Length != 2 ||
                    entry.traits[0] == entry.traits[1] ||
                    entry.introductions == null || entry.introductions.Length != 3 ||
                    Array.Exists(entry.introductions, string.IsNullOrWhiteSpace))
                    throw new ArgumentException("Invalid identity at catalog index " + i, nameof(data));
                identities[i] = new Identity(entry);
            }

            names = (string[])data.names.Clone();
            var knownNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in names)
            {
                if (string.IsNullOrWhiteSpace(name) || !knownNames.Add(name))
                    throw new ArgumentException("Catalog names must be nonempty and unique.", nameof(data));
            }

            foreach (var relationship in data.relationships)
            {
                if (relationship == null || relationship.members == null || relationship.members.Length != 2)
                    throw new ArgumentException("A relationship must contain two members.", nameof(data));
                foreach (var member in relationship.members)
                {
                    if (member == null || !knownNames.Contains(member.name) ||
                        string.IsNullOrWhiteSpace(member.introductionSuffix) || introductionSuffixes.ContainsKey(member.name))
                        throw new ArgumentException("Invalid or repeated relationship member.", nameof(data));
                    introductionSuffixes.Add(member.name, member.introductionSuffix);
                }
            }
        }

        internal GuestState[] Draw(Guid sessionId, int seatCount, IReadOnlyList<BetOption> options, Random random,
            string firstGuestName)
        {
            if (seatCount <= 0 || seatCount > Math.Min(identities.Length, names.Length))
                throw new ArgumentOutOfRangeException(nameof(seatCount));

            var identityPool = new List<Identity>(identities);
            var namePool = new List<string>(names);
            bool hasReservedGuest = !string.IsNullOrWhiteSpace(firstGuestName);
            if (hasReservedGuest) namePool.Remove(firstGuestName);
            var guests = new GuestState[seatCount];
            for (int i = 0; i < guests.Length; i++)
            {
                Identity identity = DrawOne(identityPool, random);
                string name = i == 0 && hasReservedGuest ? firstGuestName : DrawOne(namePool, random);
                string introduction = identity.Introductions[random.Next(identity.Introductions.Length)];
                if (introductionSuffixes.TryGetValue(name, out string suffix))
                    introduction += "\n" + suffix;

                int seat = i + 1;
                bool superstitious = (identity.Traits & GuestTrait.Superstitious) != 0;
                var profile = new GuestProfile(sessionId.ToString("N") + ":" + seat, identity.Id,
                    identity.Name, name, introduction, identity.Personality, identity.Traits, identity.StartingChips,
                    seat, superstitious ? random.Next(1, seatCount + 1) : (int?)null,
                    superstitious ? options[random.Next(options.Count)].Id : null);
                guests[i] = new GuestState(profile, profile.StartingChips, profile.StartingWillingness, 0, 0, 0, false);
            }
            return guests;
        }

        private static T DrawOne<T>(List<T> pool, Random random)
        {
            int index = random.Next(pool.Count);
            T item = pool[index];
            pool[index] = pool[pool.Count - 1];
            pool.RemoveAt(pool.Count - 1);
            return item;
        }

        private sealed class Identity
        {
            internal readonly int Id, StartingChips;
            internal readonly string Name, Personality;
            internal readonly string[] Introductions;
            internal readonly GuestTrait Traits;

            internal Identity(GuestCatalogData.Identity entry)
            {
                Id = entry.id;
                Name = entry.name;
                StartingChips = entry.startingChips;
                Personality = string.Join("、", entry.traits);
                Introductions = (string[])entry.introductions.Clone();
                Traits = ParseTrait(entry.traits[0]) | ParseTrait(entry.traits[1]);
            }
        }

        private static GuestTrait ParseTrait(string name)
        {
            switch (name)
            {
                case "好赌": return GuestTrait.Gambler;
                case "谨慎": return GuestTrait.Cautious;
                case "守财奴": return GuestTrait.Miser;
                case "胆大": return GuestTrait.Bold;
                case "贪心": return GuestTrait.Greedy;
                case "知足": return GuestTrait.Content;
                case "多疑": return GuestTrait.Suspicious;
                case "轻信": return GuestTrait.Trusting;
                case "随大流": return GuestTrait.Follower;
                case "迷信": return GuestTrait.Superstitious;
                default: throw new ArgumentException("Unknown guest trait: " + name);
            }
        }
    }
}
