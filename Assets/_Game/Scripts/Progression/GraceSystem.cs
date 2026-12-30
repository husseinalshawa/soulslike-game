using System.Collections.Generic;
using UnityEngine;

namespace SoulsGame.Progression
{
    // مواقع الراحة: اكتشاف بالاقتراب، جلوس عند المكتشف فقط،
    // وآخر موقع جلست عنده هو نقطة إحيائك.
    public class GraceSystem
    {
        public const float InteractRadius = 2f;

        private class Site
        {
            public int Id;
            public string Name;
            public Vector3 Position;
            public bool Discovered;
        }

        private readonly List<Site> sites = new List<Site>();

        public Vector3 RespawnPosition { get; private set; }
        public int LastRestId { get; private set; }
        public int SiteCount => sites.Count;

        public void AddSite(int id, Vector3 position, bool discovered, string name = null)
        {
            sites.Add(new Site { Id = id, Name = name ?? $"Grace {id}", Position = position, Discovered = discovered });
            if (sites.Count == 1)
            {
                RespawnPosition = position;
                LastRestId = id;
            }
        }

        private Site Find(int id)
        {
            foreach (var site in sites)
                if (site.Id == id)
                    return site;
            return null;
        }

        public bool IsDiscovered(int siteId) => Find(siteId)?.Discovered ?? false;
        public string NameOf(int siteId) => Find(siteId)?.Name ?? "";

        public List<int> DiscoveredIds()
        {
            var ids = new List<int>();
            foreach (var site in sites)
                if (site.Discovered)
                    ids.Add(site.Id);
            return ids;
        }

        public void Restore(IEnumerable<int> discovered, int lastRest)
        {
            foreach (int id in discovered)
                if (Find(id) is Site site)
                    site.Discovered = true;
            if (IsDiscovered(lastRest))
                RestAt(lastRest);
        }

        // يكتشف أقرب موقع غير مكتشف ضمن النطاق ويعيد معرّفه، وإلا -1.
        public int TryDiscover(Vector3 playerPosition)
        {
            foreach (var site in sites)
            {
                if (site.Discovered)
                    continue;
                if (Vector3.Distance(playerPosition, site.Position) <= InteractRadius)
                {
                    site.Discovered = true;
                    return site.Id;
                }
            }
            return -1;
        }

        public bool CanRest(Vector3 playerPosition, out int siteId)
        {
            foreach (var site in sites)
            {
                if (site.Discovered && Vector3.Distance(playerPosition, site.Position) <= InteractRadius)
                {
                    siteId = site.Id;
                    return true;
                }
            }
            siteId = -1;
            return false;
        }

        public void RestAt(int siteId)
        {
            if (!(Find(siteId) is Site site))
                return;
            RespawnPosition = site.Position;
            LastRestId = siteId;
        }

        public Vector3 PositionOf(int siteId)
        {
            return Find(siteId)?.Position ?? RespawnPosition;
        }
    }
}
