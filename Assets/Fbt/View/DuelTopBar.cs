using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// MOBA duel top header: team hero portrait cards flanking the match clock and alive-team counters,
    /// with bottom HP strips, ally/own combo readiness diamonds, competitive fog protection on invisible
    /// enemies, and solo-training click-to-control.
    /// </summary>
    public sealed class DuelTopBar
    {
        sealed class Card
        {
            public int UnitId;
            public VisualElement Root, Art, HpFill, UltPip;
            public Label Overlay, NamePlate;
            public string ShownLoadout;
            public float LastVisibleHp = 1f;
            public float ShownHp = -1f;
            public bool InAllies;
            public int UltState = -1;
            public string ShownOverlay;
        }

        readonly GameNet net;
        readonly VisualElement alliesContainer, enemiesContainer;
        readonly Label scoreAlly, scoreEnemy;
        readonly List<Card> cards = new List<Card>();
        int shownAllyScore = -1, shownEnemyScore = -1;

        public DuelTopBar(VisualElement root, GameNet net)
        {
            this.net = net;
            alliesContainer = root.Q("top-allies");
            enemiesContainer = root.Q("top-enemies");
            scoreAlly = root.Q<Label>("score-ally");
            scoreEnemy = root.Q<Label>("score-enemy");
        }

        public void Update(Simulation world, Simulation remote, Unit own)
        {
            if (alliesContainer == null || enemiesContainer == null) return;

            int count = world != null ? world.Units.Count : 0;
            while (cards.Count < count) cards.Add(CreateCard(cards.Count));

            int ownTeam = own?.Team ?? 0;
            int allyAlive = 0, enemyAlive = 0;
            bool canSelect = net != null && net.CanPreview;

            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                var predicted = i < count ? world.Units[i] : null;
                if (predicted == null || predicted.Kind != UnitKind.Hero || string.IsNullOrEmpty(predicted.Loadout))
                {
                    card.Root.style.display = DisplayStyle.None;
                    continue;
                }

                bool isOwn = own != null && predicted.Id == own.Id;
                var drawnSim = isOwn ? world : (remote ?? world);
                var unit = isOwn ? predicted : (remote?.GetUnit(predicted.Id) ?? predicted);
                if (unit == null)
                {
                    card.Root.style.display = DisplayStyle.None;
                    continue;
                }

                card.Root.style.display = DisplayStyle.Flex;
                card.Root.pickingMode = canSelect ? PickingMode.Position : PickingMode.Ignore;

                bool isAllySide = unit.Team == ownTeam;
                if (isAllySide && unit.IsAlive) allyAlive++;
                else if (!isAllySide && unit.IsAlive) enemyAlive++;

                if (card.Root.parent == null || card.InAllies != isAllySide)
                {
                    card.InAllies = isAllySide;
                    (isAllySide ? alliesContainer : enemiesContainer).Add(card.Root);
                }

                if (card.ShownLoadout != unit.Loadout)
                {
                    card.ShownLoadout = unit.Loadout;
                    var vis = HeroVisual.For(unit.Loadout);
                    var tex = vis.TopBannerTexture != null ? vis.TopBannerTexture : vis.PortraitTexture;
                    card.Art.style.backgroundImage = tex != null ? new StyleBackground(tex) : StyleKeyword.None;
                    card.NamePlate.text = vis.ShortName;
                    card.Root.tooltip = vis.Name;
                }

                bool dead = !unit.IsAlive;
                bool fogged = !isAllySide && !dead && (unit.IsHiddenByItem || (own != null && !world.IsVisibleToTeam(unit, own.Team)));
                card.Root.EnableInClassList("own-card", isOwn);
                card.Root.EnableInClassList("ally-card", isAllySide && !isOwn);
                card.Root.EnableInClassList("enemy-card", !isAllySide);
                card.Root.EnableInClassList("dead", dead);
                card.Root.EnableInClassList("fogged", fogged);
                card.Root.EnableInClassList("stunned", !dead && !fogged && unit.IsStunned);
                card.Root.EnableInClassList("selectable", canSelect && !dead && !isOwn);

                float hpFrac = dead ? 0f
                    : fogged ? card.LastVisibleHp
                    : unit.MaxHealth > 0f ? Mathf.Clamp01(unit.Health / unit.MaxHealth) : 0f;
                if (!fogged && !dead) card.LastVisibleHp = hpFrac;

                if (Mathf.Abs(hpFrac - card.ShownHp) > 0.001f)
                {
                    card.ShownHp = hpFrac;
                    card.HpFill.style.scale = new Scale(new Vector2(hpFrac, 1f));
                }

                string overlay = dead ? "✕" : fogged ? "?" : "";
                if (card.ShownOverlay != overlay)
                {
                    card.ShownOverlay = overlay;
                    card.Overlay.text = overlay;
                    card.Overlay.style.display = overlay.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                }

                UpdateUltPip(card, drawnSim, unit, showUlt: isAllySide);
            }

            bool useRoundScore = world != null && world.Rounds.Enabled;
            int allyVal = useRoundScore ? world.Rounds.ScoreOf(ownTeam) : allyAlive;
            int enemyVal = useRoundScore ? world.Rounds.ScoreOf(1 - ownTeam) : enemyAlive;

            if (scoreAlly != null && allyVal != shownAllyScore)
            {
                shownAllyScore = allyVal;
                scoreAlly.text = (useRoundScore || count > 0) ? allyVal.ToString() : "0";
            }
            if (scoreEnemy != null && enemyVal != shownEnemyScore)
            {
                shownEnemyScore = enemyVal;
                scoreEnemy.text = (useRoundScore || count > 0) ? enemyVal.ToString() : "0";
            }
        }

        static void UpdateUltPip(Card card, Simulation sim, Unit unit, bool showUlt)
        {
            if (!showUlt)
            {
                if (card.UltState != 0)
                {
                    card.UltState = 0;
                    card.UltPip.style.display = DisplayStyle.None;
                }
                return;
            }

            Ability combo = null;
            for (int i = 0; i < unit.Abilities.Count; i++)
            {
                if (unit.Abilities[i].IsCombo)
                {
                    combo = unit.Abilities[i];
                    break;
                }
            }

            if (combo == null)
            {
                if (card.UltState != 0)
                {
                    card.UltState = 0;
                    card.UltPip.style.display = DisplayStyle.None;
                }
                return;
            }

            int state; // 1 = cooling/dead, 2 = ready, 3 = active
            if (!unit.IsAlive)
                state = 1;
            else if (unit.IsComboProtected || unit.Casting == combo || (sim != null && combo.ActiveWindowFraction(sim, unit, out _) >= 0f))
                state = 3;
            else if (combo.IsReady && (sim == null || (!combo.IsExhausted(sim, unit) && !combo.IsLocked(sim, unit))))
                state = 2;
            else
                state = 1;

            if (card.UltState != state)
            {
                card.UltState = state;
                card.UltPip.style.display = DisplayStyle.Flex;
                card.UltPip.EnableInClassList("cooling", state == 1);
                card.UltPip.EnableInClassList("ready", state == 2);
                card.UltPip.EnableInClassList("active", state == 3);
            }
        }

        Card CreateCard(int unitId)
        {
            var root = new VisualElement();
            root.AddToClassList("top-card");

            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("top-card-art");

            var namePlate = new Label { pickingMode = PickingMode.Ignore };
            namePlate.AddToClassList("top-card-name");

            var overlay = new Label { pickingMode = PickingMode.Ignore };
            overlay.AddToClassList("top-card-overlay");
            overlay.style.display = DisplayStyle.None;

            var hpTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            hpTrack.AddToClassList("top-hp-track");
            var hpFill = new VisualElement { pickingMode = PickingMode.Ignore };
            hpFill.AddToClassList("top-hp-fill");
            hpTrack.Add(hpFill);

            var ultPip = new VisualElement { pickingMode = PickingMode.Ignore };
            ultPip.AddToClassList("top-ult-pip");
            ultPip.style.display = DisplayStyle.None;

            root.Add(art);
            root.Add(namePlate);
            root.Add(overlay);
            root.Add(hpTrack);
            root.Add(ultPip);

            var card = new Card
            {
                UnitId = unitId,
                Root = root,
                Art = art,
                HpFill = hpFill,
                UltPip = ultPip,
                Overlay = overlay,
                NamePlate = namePlate,
            };

            root.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 || net == null || !net.CanPreview) return;
                e.StopPropagation();
                net.SelectTestHero(card.UnitId);
            });

            return card;
        }
    }
}
