using System;
using System.Collections.Generic;
using System.Text;
using ProjectX.CombatBackend;
using ProjectX.TileBattle;

namespace ProjectX.SectorBattle
{
    public interface ISectorCombatAbility
    {
        int ModifyDamagePercent(SectorAbilityContext context, int currentPercent);
        int ModifyExhaustionPercent(SectorAbilityContext context, int currentPercent);
    }

    public sealed class SectorAbilityContext
    {
        public SectorBattleSimulation Simulation;
        public SectorFormation Formation;
        public SectorFormation Target;
        public SectorState Sector;
        public bool Flanking;
        public bool RangedSupport;
    }

    /// <summary>
    /// Deterministic coarse battlefield. Exact positions are deliberately absent: formations
    /// occupy sectors, and frontage selects which ones participate on each resolution tick.
    /// </summary>
    public sealed class SectorBattleSimulation : IBattleSimulation
    {
        private sealed class Attack
        {
            public SectorFormation Attacker, Target;
            public SectorCoord TargetSector;
            public bool Flanking, RearAttack, Ranged, RangedSupport;
        }

        private readonly Dictionary<SectorCoord, SectorState> sectors = new Dictionary<SectorCoord, SectorState>();
        private readonly List<SectorFormation> formations = new List<SectorFormation>();
        private readonly List<SectorCombatEvent> events = new List<SectorCombatEvent>();
        private readonly List<ISectorCombatAbility> abilities = new List<ISectorCombatAbility>();
        private readonly Dictionary<int, SectorCoord> presentationFlankTargets = new Dictionary<int, SectorCoord>();
        private readonly HashSet<int> presentationRearAttackers = new HashSet<int>();
        private BattleSimulationRequest request;
        private BattleSimulationOutcome outcome = new BattleSimulationOutcome();
        private SectorBattleRules rules;
        private bool started;
        private bool commandsInitialized;
        private readonly int[] initialStrengthBySide = new int[2];
        private readonly int[] enemyReserveOccupationTicks = new int[2];
        private string decisiveCollapseReason;

        public BattleSimulationType SimulationType => BattleSimulationType.Sector;
        public int Tick { get; private set; }
        public bool IsStarted => started;
        public bool IsResolved => outcome.Finished;
        public int WinningSide => outcome.WinningSide;
        public IReadOnlyList<SectorFormation> Formations => formations;
        public IReadOnlyList<SectorCombatEvent> Events => events;
        public IEnumerable<SectorState> Sectors => sectors.Values;
        public SectorBattleRules Rules => rules;
        public SectorCommandController Commands { get; private set; }
        public IReadOnlyList<SectorCommandGroup> CommandGroups => Commands.Groups;
        public bool PrototypeAIEnabled { get; set; } = true;

        public SectorBattleSimulation(SectorBattleRules configuredRules = null)
        {
            rules = configuredRules != null ? configuredRules : SectorBattleRules.Current;
            if (rules == null) throw new InvalidOperationException("A Resources/SectorBattleRules asset is required.");
            Commands = new SectorCommandController(this);
            CreateGrid();
        }

        public void Initialize(BattleSimulationRequest value)
        {
            request = value ?? throw new ArgumentNullException(nameof(value));
            formations.Clear(); events.Clear(); outcome = new BattleSimulationOutcome(); Tick = 0; started = false; commandsInitialized = false;
            presentationFlankTargets.Clear(); presentationRearAttackers.Clear();
            initialStrengthBySide[0] = initialStrengthBySide[1] = 0; decisiveCollapseReason = null;
            enemyReserveOccupationTicks[0] = enemyReserveOccupationTicks[1] = 0;
            CreateGrid();
            foreach (BattleFormationInput formation in value.Formations) AddFormation(formation);
            Commands.Initialize(value); commandsInitialized = true;
        }

        public void AddFormation(BattleFormationInput input)
        {
            if (input == null || input.Unit == null || formations.Exists(item => item.Id == input.FormationId)) return;
            // Generic battles enter from their side's reserve. DeploymentColumn now carries
            // the stable BattleLane id; the default value is Centre, while scenarios may
            // explicitly use either outer manoeuvre lane.
            BattleLane lane = (BattleLane)Math.Max(0, Math.Min(4, input.DeploymentColumn));
            SectorCoord coordinate = new SectorCoord(lane,
                input.Side == 0 ? BattleDepth.SideAReserve : BattleDepth.SideBReserve);
            TileBattleUnitDefinition combat = TileBattleCampaignAdapter.CreateDefinition(input.Unit);
            SectorFormation formation = new SectorFormation { Id = input.FormationId, Side = input.Side == 0 ? 0 : 1,
                Source = input.Unit, Combat = combat, Strength = input.Strength > 0 ? input.Strength : combat.Strength,
                Ammunition = combat.Ammunition, Sector = coordinate, MovementTarget = coordinate };
            formations.Add(formation); sectors[coordinate].Formations.Add(formation);
            initialStrengthBySide[formation.Side] += Math.Max(0, formation.Strength);
            if (commandsInitialized) Commands.AddFormation(formation);
        }

        public void StartBattle()
        {
            if (started) return;
            Commands.NormalizeGroupDeployment();
            started = true;
            Commands.LockMembership();
            formations.Sort((a, b) => a.Id.CompareTo(b.Id));
            Log("Sector battle started with " + CountActive(0) + " vs " + CountActive(1) + " formations");
        }

        public bool IssueMove(int formationId, SectorCoord destination)
        {
            SectorFormation formation = formations.Find(item => item.Id == formationId);
            if (formation == null || !formation.Active || formation.Moving || !sectors.ContainsKey(destination) ||
                !MovementAdjacent(formation.Sector, destination)) return false;
            if (IsSectorContested(formation.Sector))
            {
                int retreatDirection = formation.Side == 0 ? -1 : 1;
                int depthDelta = (int)destination.Depth - (int)formation.Sector.Depth;
                if (depthDelta != retreatDirection) return false;
            }
            foreach (SectorFormation enemy in formations)
                if (enemy.Active && enemy.Side != formation.Side && enemy.Moving && enemy.Sector.Equals(destination) &&
                    enemy.MovementTarget.Equals(formation.Sector)) return false;
            SectorTerrainRule terrain = rules.Terrain(sectors[destination].Terrain);
            if (sectors[destination].Terrain == SectorTerrain.Mountain && !HasTag(formation, "Mountaineer")) return false;
            int speed = formation.Source != null ? Math.Max(1, formation.Source.actions) :
                formation.Combat != null ? Math.Max(1, formation.Combat.Actions) : 1;
            int terrainCost = terrain != null ? Math.Max(1, terrain.movementCost) : 1;
            if (sectors[destination].Terrain == SectorTerrain.Forest && TerrainSpecialist(formation, SectorTerrain.Forest)) terrainCost = 1;
            int cost = terrainCost * 4;
            int laneDelta = Math.Sign((int)destination.Lane - (int)formation.Sector.Lane);
            int movementDepthDelta = Math.Sign((int)destination.Depth - (int)formation.Sector.Depth);
            int directionDot = formation.MovementCarryLaneDelta * laneDelta +
                formation.MovementCarryDepthDelta * movementDepthDelta;
            formation.ResetMovementCarryOnTick = formation.MovementPointCarry > 0 &&
                formation.HasMovementCarryDirection && directionDot < 0;
            if (formation.MovementPointCarry <= 0 || !formation.HasMovementCarryDirection)
            {
                formation.HasMovementCarryDirection = true;
                formation.MovementCarryLaneDelta = laneDelta;
                formation.MovementCarryDepthDelta = movementDepthDelta;
            }
            formation.Moving = true; formation.State = SectorFormationState.Moving; formation.MovementTarget = destination;
            formation.MovementPointsPerTick = speed;
            formation.MovementTicksTotal = cost;
            formation.MovementTicksRemaining = Math.Max(0, cost - formation.MovementPointCarry);
            Emit(SectorPresentationEventType.MovementStarted, formation, null, destination,
                Name(formation) + " began moving from " + formation.Sector + " to " + destination);
            return true;
        }

        public bool TriggerWarcry(int formationId)
        {
            SectorFormation formation = formations.Find(item => item.Id == formationId);
            if (formation == null || !formation.Active || !HasTag(formation, "Warcry")) return false;
            formation.WarcryTicks = Math.Max(1, rules.warcryDurationTicks);
            Emit(SectorPresentationEventType.Warcry, formation, null, formation.Sector, Name(formation) + " used Warcry"); return true;
        }

        public void SetTerrain(SectorCoord coordinate, SectorTerrain terrain)
        { if (sectors.TryGetValue(coordinate, out SectorState sector)) sector.Terrain = terrain; }

        public SectorBattleMapType MapType { get; private set; } = SectorBattleMapType.OpenGrassland;
        public SectorTerrain TerrainAt(SectorCoord coordinate)
            => sectors.TryGetValue(coordinate, out SectorState sector) ? sector.Terrain : SectorTerrain.Other;
        public bool CanEnterTerrain(SectorFormation formation, SectorCoord coordinate)
            => formation != null && sectors.ContainsKey(coordinate) &&
               (sectors[coordinate].Terrain != SectorTerrain.Mountain || HasTag(formation, "Mountaineer"));

        public void ApplyMapType(SectorBattleMapType mapType)
        {
            if (started) return;
            MapType = mapType;
            foreach (SectorState sector in sectors.Values)
                sector.Terrain = mapType == SectorBattleMapType.DenseForest ? SectorTerrain.Forest :
                    mapType == SectorBattleMapType.MountainPass && sector.Coordinate.Lane != BattleLane.Centre
                        ? SectorTerrain.Mountain : SectorTerrain.OpenPlain;

            if (mapType != SectorBattleMapType.MountainPass) return;
            // A pass has one usable deployment corridor. Move invalid wing deployments into
            // the matching centre-depth sector before command groups are locked.
            foreach (SectorFormation formation in formations)
            {
                if (formation.Sector.Lane == BattleLane.Centre || HasTag(formation, "Mountaineer")) continue;
                sectors[formation.Sector].Formations.Remove(formation);
                SectorCoord destination = new SectorCoord(BattleLane.Centre, formation.Sector.Depth);
                formation.Sector = formation.MovementTarget = destination;
                sectors[destination].Formations.Add(formation);
            }
        }

        public void RegisterAbility(ISectorCombatAbility ability)
        { if (ability != null && !abilities.Contains(ability)) abilities.Add(ability); }

        public bool IssueGroupMove(int groupId, SectorCoord destination) => Commands.IssueMove(groupId, destination);
        public bool IssueGroupOrder(int groupId, SectorGroupOrder order) => Commands.IssueOrder(groupId, order);
        public bool IsSectorContested(SectorCoord coordinate) => sectors.TryGetValue(coordinate, out SectorState state) && Control(state) == SectorControl.Contested;
        public bool IsEnemyApproaching(SectorCoord coordinate, int side)
        {
            foreach (SectorFormation formation in formations)
                if (formation.Active && formation.Side != side && formation.Moving && formation.MovementTarget.Equals(coordinate)) return true;
            return false;
        }
        internal void PlaceFormationForSetup(int formationId, SectorCoord coordinate)
        {
            if (started || !sectors.ContainsKey(coordinate)) return;
            SectorFormation formation = formations.Find(item => item.Id == formationId); if (formation == null) return;
            sectors[formation.Sector].Formations.Remove(formation); formation.Sector = coordinate; formation.MovementTarget = coordinate;
            sectors[coordinate].Formations.Add(formation);
        }

        public void TickBattle()
        {
            if (!started || outcome.Finished) return;
            Tick++;
            Commands.Tick();
            ResolveMovement();
            ResolveOpeningThrowablesOnArrival();
            if (Tick % Math.Max(1, rules.combatIntervalTicks) == 0)
            {
                List<Attack> attacks = BuildAttacks();
                ResolveAttacks(attacks);
            }
            ResolveStates();
            ResolveBacklineCollapse();
            ResolveEnemyReserveOccupation();
            // Commands.Tick() runs before movement so it can issue this tick's orders. Movement
            // may subsequently change every member's authoritative sector, so update the command
            // group's cached location before the UI or player can issue the next order.
            Commands.SynchronizeLocations();
            if (Tick >= Math.Max(1, rules.maximumTicks)) FinishByStrength("Safety tick limit reached");
            else CheckVictory();
        }

        private List<Attack> BuildAttacks()
        {
            List<Attack> attacks = new List<Attack>();
            presentationFlankTargets.Clear(); presentationRearAttackers.Clear();
            HashSet<int> committedFlankAttackers = new HashSet<int>();
            HashSet<int> committedRangedAttackers = new HashSet<int>();
            List<SectorState> ordered = OrderedSectors();
            foreach (SectorState sector in ordered)
            {
                if (Control(sector) != SectorControl.Contested) continue;
                List<SectorFormation> activeA = DirectParticipants(sector, 0);
                List<SectorFormation> activeB = DirectParticipants(sector, 1);
                LogOnce(sector.Coordinate + ": Base Frontage " + activeA.Count + "v" + activeB.Count);
                AddPairedAttacks(attacks, activeA, activeB, sector.Coordinate, false);
                AddFlankAttacks(attacks, sector, 0, activeB, committedFlankAttackers);
                AddFlankAttacks(attacks, sector, 1, activeA, committedFlankAttackers);
            }
            AddAdjacentRangedEngagements(attacks, ordered, committedRangedAttackers);
            AddRangedSupport(attacks, ordered, committedRangedAttackers);
            attacks.Sort((a, b) => { int id = a.Attacker.Id.CompareTo(b.Attacker.Id); return id != 0 ? id : a.Target.Id.CompareTo(b.Target.Id); });
            return attacks;
        }

        private void ResolveOpeningThrowablesOnArrival()
        {
            List<Attack> throws = new List<Attack>();
            foreach (SectorState sector in OrderedSectors())
            {
                if (Control(sector) != SectorControl.Contested) continue;
                for (int side = 0; side <= 1; side++)
                {
                    List<SectorFormation> arrivals = sector.Formations.FindAll(attacker => attacker.Active &&
                        attacker.Side == side && attacker.ArrivalTick == Tick && attacker.Combat != null &&
                        attacker.Combat.OpeningThrowable && attacker.Ammunition > 0 &&
                        attacker.OpeningVolleyTargets.Count == 0);
                    List<SectorFormation> enemies = sector.Formations.FindAll(target => target.Active && target.Side != side);
                    if (arrivals.Count == 0 || enemies.Count == 0) continue;
                    arrivals.Sort((a, b) => a.Id.CompareTo(b.Id));
                    enemies.Sort((a, b) =>
                    {
                        int strength = a.Strength.CompareTo(b.Strength);
                        return strength != 0 ? strength : a.Id.CompareTo(b.Id);
                    });
                    SectorFormation focus = enemies[0];
                    int focusedCount = (arrivals.Count + 1) / 2;
                    List<SectorFormation> spreadTargets = enemies.Count > 1
                        ? enemies.GetRange(1, enemies.Count - 1) : enemies;
                    for (int i = 0; i < arrivals.Count; i++)
                    {
                        SectorFormation target = i < focusedCount ? focus :
                            spreadTargets[(i - focusedCount) % spreadTargets.Count];
                        throws.Add(new Attack { Attacker = arrivals[i], Target = target,
                            TargetSector = sector.Coordinate, Ranged = true });
                    }
                }
            }
            Dictionary<int, int> damage = new Dictionary<int, int>();
            Dictionary<int, int> morale = new Dictionary<int, int>();
            for (int i = 0; i < throws.Count; i++)
            {
                Attack openingThrow = throws[i];
                SectorFormation attacker = openingThrow.Attacker;
                attacker.OpeningVolleyTargets.Add(openingThrow.Target.Id);
                attacker.Ammunition--;
                int value = Math.Max(1, attacker.Combat.RangedDamage) + Math.Max(0, attacker.Combat.RangedAPDamage);
                damage[openingThrow.Target.Id] = damage.TryGetValue(openingThrow.Target.Id, out int current)
                    ? current + value : value;
                morale[openingThrow.Target.Id] = morale.TryGetValue(openingThrow.Target.Id, out int currentMorale)
                    ? currentMorale + Math.Max(1, value / 2) : Math.Max(1, value / 2);
                Emit(SectorPresentationEventType.Attack, attacker, openingThrow.Target, openingThrow.TargetSector,
                    Name(attacker) + " used its opening throwable on entering contact with " + Name(openingThrow.Target));
                events[events.Count - 1].Damage = value;
                events[events.Count - 1].RangedAttack = true;
                Log(Name(attacker) + " used Opening Throwable against " + Name(openingThrow.Target));
            }
            foreach (SectorFormation target in formations)
            {
                if (!target.Active) continue;
                if (damage.TryGetValue(target.Id, out int amount)) target.Strength = Math.Max(0, target.Strength - amount);
                if (morale.TryGetValue(target.Id, out int moraleDamage)) target.Morale = Math.Max(0, target.Morale - moraleDamage);
            }
        }

        private void AddPairedAttacks(List<Attack> attacks, List<SectorFormation> a, List<SectorFormation> b,
            SectorCoord targetSector, bool flanking)
        {
            if (a.Count == 0 || b.Count == 0) return;
            for (int i = 0; i < a.Count; i++) attacks.Add(new Attack { Attacker = a[i], Target = b[i % b.Count], TargetSector = targetSector, Flanking = flanking });
            for (int i = 0; i < b.Count; i++) attacks.Add(new Attack { Attacker = b[i], Target = a[i % a.Count], TargetSector = targetSector, Flanking = flanking });
        }

        private void AddFlankAttacks(List<Attack> attacks, SectorState target, int side, List<SectorFormation> defenders,
            HashSet<int> committedAttackers)
        {
            if (defenders.Count == 0) return;
            Dictionary<int, int> flankCountByTarget = new Dictionary<int, int>();
            foreach (SectorCoord sourceCoord in FlankSources(target.Coordinate))
            {
                SectorState source = sectors[sourceCoord];
                SectorControl wanted = side == 0 ? SectorControl.SideA : SectorControl.SideB;
                if (Control(source) != wanted) continue;
                List<SectorFormation> attackers = CombatCapable(source, side);
                attackers.RemoveAll(item => item.UsingRangedRole || item.Moving || committedAttackers.Contains(item.Id));
                attackers.Sort(CompareFormation);
                int count = Math.Min(Math.Max(0, rules.flankFrontage), attackers.Count);
                if (count <= 0) continue;
                LogOnce(sourceCoord + " grants +" + count + " flank frontage into " + target.Coordinate + " for Side " + SideName(side));
                for (int i = 0; i < count; i++)
                {
                    SectorFormation defender = LeastFlanked(defenders, flankCountByTarget);
                    int previous = flankCountByTarget.TryGetValue(defender.Id, out int value) ? value : 0;
                    attacks.Add(new Attack { Attacker = attackers[i], Target = defender,
                        TargetSector = target.Coordinate, Flanking = true, RearAttack = previous > 0 });
                    presentationFlankTargets[attackers[i].Id] = target.Coordinate;
                    if (previous > 0) presentationRearAttackers.Add(attackers[i].Id);
                    committedAttackers.Add(attackers[i].Id);
                    flankCountByTarget[defender.Id] = previous + 1;
                }
            }
            AddRearAttacks(attacks, target, side, defenders, flankCountByTarget, committedAttackers);
        }

        private void AddRearAttacks(List<Attack> attacks, SectorState target, int side, List<SectorFormation> defenders,
            Dictionary<int, int> flankCountByTarget, HashSet<int> committedAttackers)
        {
            int rearDepth = (int)target.Coordinate.Depth + (side == 0 ? 1 : -1);
            if (rearDepth < 0 || rearDepth > 4) return;
            SectorCoord sourceCoord = new SectorCoord(target.Coordinate.Lane, (BattleDepth)rearDepth);
            SectorControl wanted = side == 0 ? SectorControl.SideA : SectorControl.SideB;
            if (Control(sectors[sourceCoord]) != wanted) return;
            List<SectorFormation> attackers = CombatCapable(sectors[sourceCoord], side);
            attackers.RemoveAll(item => item.UsingRangedRole || item.Moving || committedAttackers.Contains(item.Id)); attackers.Sort(CompareFormation);
            int count = Math.Min(Math.Max(0, rules.flankFrontage), attackers.Count);
            for (int i = 0; i < count; i++)
            {
                SectorFormation defender = LeastFlanked(defenders, flankCountByTarget);
                flankCountByTarget[defender.Id] = flankCountByTarget.TryGetValue(defender.Id, out int value) ? value + 1 : 1;
                attacks.Add(new Attack { Attacker = attackers[i], Target = defender,
                    TargetSector = target.Coordinate, Flanking = true, RearAttack = true });
                presentationFlankTargets[attackers[i].Id] = target.Coordinate;
                presentationRearAttackers.Add(attackers[i].Id);
                committedAttackers.Add(attackers[i].Id);
            }
        }

        private static SectorFormation LeastFlanked(List<SectorFormation> defenders, Dictionary<int, int> counts)
        {
            SectorFormation best = defenders[0]; int bestCount = counts.TryGetValue(best.Id, out int value) ? value : 0;
            for (int i = 1; i < defenders.Count; i++)
            {
                int count = counts.TryGetValue(defenders[i].Id, out value) ? value : 0;
                if (count < bestCount || count == bestCount && defenders[i].Id < best.Id)
                { best = defenders[i]; bestCount = count; }
            }
            return best;
        }

        private void AddAdjacentRangedEngagements(List<Attack> attacks, List<SectorState> ordered,
            HashSet<int> committedAttackers)
        {
            for (int sourceIndex = 0; sourceIndex < ordered.Count; sourceIndex++)
            {
                SectorState source = ordered[sourceIndex];
                SectorControl sourceControl = Control(source);
                if (sourceControl != SectorControl.SideA && sourceControl != SectorControl.SideB) continue;
                int sourceSide = sourceControl == SectorControl.SideA ? 0 : 1;

                List<SectorCoord> neighbours = MovementNeighbours(source.Coordinate);
                for (int n = 0; n < neighbours.Count; n++)
                {
                    SectorCoord targetCoord = neighbours[n];
                    if (source.Coordinate.CompareTo(targetCoord) >= 0) continue; // resolve each pair once
                    SectorState target = sectors[targetCoord];
                    SectorControl targetControl = Control(target);
                    if (targetControl != (sourceSide == 0 ? SectorControl.SideB : SectorControl.SideA)) continue;

                    AddAdjacentRangedVolley(attacks, source, sourceSide, target, 1 - sourceSide, committedAttackers);
                    AddAdjacentRangedVolley(attacks, target, 1 - sourceSide, source, sourceSide, committedAttackers);
                }
            }
        }

        private void AddAdjacentRangedVolley(List<Attack> attacks, SectorState source, int side,
            SectorState target, int targetSide, HashSet<int> committedAttackers)
        {
            List<SectorFormation> ranged = CombatCapable(source, side);
            ranged.RemoveAll(item => item.Moving || !item.Ranged || item.Ammunition == 0 || committedAttackers.Contains(item.Id));
            ranged.Sort(CompareFormation);
            int count = Math.Min(FrontageForSide(source, side, ranged), ranged.Count);
            if (count <= 0) return;

            List<SectorFormation> defenders = OrderedParticipants(target, targetSide, false);
            if (defenders.Count == 0) return;
            for (int i = 0; i < count; i++)
            {
                SectorFormation attacker = ranged[i];
                SectorFormation defender = defenders[i % defenders.Count];
                attacks.Add(new Attack { Attacker = attacker, Target = defender,
                    TargetSector = target.Coordinate, Ranged = true, RangedSupport = false });
                committedAttackers.Add(attacker.Id);
            }
            LogOnce(source.Coordinate + " exchanges ranged fire with " + target.Coordinate +
                " (" + count + "/" + FrontageForSide(source, side, ranged) + " frontage for Side " + SideName(side) + ")");
        }

        private void AddRangedSupport(List<Attack> attacks, List<SectorState> ordered,
            HashSet<int> committedAttackers)
        {
            foreach (SectorFormation ranged in formations)
            {
                if (!ranged.Active || ranged.Moving || !ranged.Ranged || ranged.Ammunition == 0 ||
                    committedAttackers.Contains(ranged.Id) || Control(sectors[ranged.Sector]) == SectorControl.Contested) continue;
                SectorState target = null;
                foreach (SectorCoord candidate in SectorsInRange(ranged.Sector, Math.Max(1, rules.rangedAdjacentRange)))
                    if (Control(sectors[candidate]) == SectorControl.Contested && HasEnemy(sectors[candidate], ranged.Side))
                    { target = sectors[candidate]; break; }
                if (target == null) continue;
                List<SectorFormation> enemies = CombatCapable(target, 1 - ranged.Side);
                enemies.Sort(CompareFormation); if (enemies.Count == 0) continue;
                attacks.Add(new Attack { Attacker = ranged, Target = enemies[0], TargetSector = target.Coordinate,
                    Ranged = true, RangedSupport = true });
                committedAttackers.Add(ranged.Id);
            }
        }

        private void ResolveAttacks(List<Attack> attacks)
        {
            Dictionary<int, int> damage = new Dictionary<int, int>();
            Dictionary<int, int> morale = new Dictionary<int, int>();
            foreach (Attack attack in attacks)
            {
                if (!attack.Attacker.Active || !attack.Target.Active) continue;
                if (attack.Ranged && attack.Attacker.Ammunition > 0) attack.Attacker.Ammunition--;
                int value = AttackDamage(attack);
                Emit(SectorPresentationEventType.Attack, attack.Attacker, attack.Target, attack.TargetSector, string.Empty);
                events[events.Count - 1].Damage = value;
                events[events.Count - 1].RangedAttack = attack.Ranged;
                if (!damage.ContainsKey(attack.Target.Id)) damage[attack.Target.Id] = 0;
                damage[attack.Target.Id] += value;
                if (value > 0)
                {
                    int moraleDamage = Math.Max(1, value / 2) + (attack.Flanking ? Math.Max(0, rules.flankMoralePenalty) : 0);
                    if (!morale.ContainsKey(attack.Target.Id)) morale[attack.Target.Id] = 0;
                    morale[attack.Target.Id] += moraleDamage;
                }
                int exhaustion = Math.Max(0, rules.exhaustionPerAttack);
                if (HasTag(attack.Attacker, "Disciplined")) exhaustion = exhaustion * rules.disciplinedExhaustionPercent / 100;
                SectorAbilityContext exhaustionContext = new SectorAbilityContext { Simulation = this,
                    Formation = attack.Attacker, Target = attack.Target, Sector = sectors[attack.TargetSector],
                    Flanking = attack.Flanking, RangedSupport = attack.RangedSupport };
                foreach (ISectorCombatAbility ability in abilities)
                    exhaustion = ability.ModifyExhaustionPercent(exhaustionContext, exhaustion);
                attack.Attacker.Exhaustion = Math.Min(1000, attack.Attacker.Exhaustion + exhaustion);
            }
            foreach (SectorFormation target in formations)
            {
                if (!target.Active) continue;
                if (damage.TryGetValue(target.Id, out int amount)) target.Strength = Math.Max(0, target.Strength - amount);
                if (morale.TryGetValue(target.Id, out int moraleDamage)) target.Morale = Math.Max(0, target.Morale - moraleDamage);
            }
        }

        private int AttackDamage(Attack attack)
        {
            SectorFormation attacker = attack.Attacker;
            int baseDamage = attack.Ranged ? Math.Max(1, attacker.Combat.RangedDamage) : Math.Max(1, attacker.Combat.MeleeDamage);
            int apDamage = attack.Ranged ? Math.Max(0, attacker.Combat.RangedAPDamage) : Math.Max(0, attacker.Combat.MeleeAPDamage);
            int attackTimeMilli = attack.Ranged ? Math.Max(10, attacker.Combat.RangedAttackTimeMilli) :
                Math.Max(10, attacker.Combat.MeleeAttackTimeMilli);
            int maximum = Math.Max(1, attacker.Combat.Strength);
            int percent = Math.Max(10, attacker.Strength * 100 / maximum);
            SectorState battleSector = sectors[attack.TargetSector];
            SectorTerrainRule terrain = rules.Terrain(battleSector.Terrain);
            if (terrain != null && !TerrainSpecialist(attacker, battleSector.Terrain))
                percent = percent * terrain.combatEffectivenessPercent / 100;
            if (PhalanxActive(attacker, battleSector, attack.Flanking)) percent = percent * rules.phalanxCombatPercent / 100;
            if (HasFriendlyWarchief(attacker.Side, battleSector)) percent = percent * rules.warchiefCombatPercent / 100;
            if (attacker.WarcryTicks > 0) percent = percent * rules.warcryCombatPercent / 100;
            SectorAbilityContext context = new SectorAbilityContext { Simulation = this, Formation = attacker,
                Target = attack.Target, Sector = battleSector, Flanking = attack.Flanking, RangedSupport = attack.RangedSupport };
            foreach (ISectorCombatAbility ability in abilities) percent = ability.ModifyDamagePercent(context, percent);
            if (attack.RangedSupport) percent = percent * rules.rangedSupportDamagePercent / 100;

            // Exhaustion slows the effective attack rate instead of directly reducing the damage of each strike.
            int attackSpeedPercent = Math.Max(25, 100 - attacker.Exhaustion / 12);
            long effectiveAttackTimeMilli = (long)attackTimeMilli * 100 / attackSpeedPercent;
            long denominator = Math.Max(1L, effectiveAttackTimeMilli * Math.Max(1, rules.ticksPerSecond));
            long normalMilli = (long)baseDamage * percent * 10000L / denominator;
            long armorPiercingMilli = (long)apDamage * percent * 10000L / denominator;

            int mitigation = Math.Max(0, attack.Target.Combat.ArmorPercent);
            if (!attack.Flanking) mitigation += Math.Max(0, attack.Target.Combat.ShieldPercent);
            mitigation = Math.Min(90, mitigation);
            long totalMilli = normalMilli * (100 - mitigation) / 100 + armorPiercingMilli;
            if (attack.Ranged)
            {
                totalMilli += attacker.RangedDamageRemainderMilli;
                attacker.RangedDamageRemainderMilli = (int)(totalMilli % 1000L);
            }
            else
            {
                totalMilli += attacker.MeleeDamageRemainderMilli;
                attacker.MeleeDamageRemainderMilli = (int)(totalMilli % 1000L);
            }
            return (int)Math.Min(int.MaxValue, totalMilli / 1000L);
        }

        private bool PhalanxActive(SectorFormation formation, SectorState sector, bool attackedFromFlank)
        {
            if (attackedFromFlank || formation.Combat.FormationType != TileFormationType.Phalanx) return false;
            SectorTerrainRule terrain = rules.Terrain(sector.Terrain); if (terrain != null && !terrain.allowsPhalanx) return false;
            int count = 0; foreach (SectorFormation friendly in sector.Formations)
                if (friendly.Active && friendly.Side == formation.Side && friendly.Combat.FormationType == TileFormationType.Phalanx) count++;
            return count >= Math.Max(1, rules.phalanxRequiredFormations);
        }

        private bool HasFriendlyWarchief(int side, SectorState sector)
        { return sector.Formations.Exists(item => item.Active && item.Side == side && HasTag(item, "Warchief")); }

        private void ResolveMovement()
        {
            foreach (SectorFormation formation in formations)
            {
                if (!formation.Active) continue;
                if (formation.WarcryTicks > 0) formation.WarcryTicks--;
                if (!formation.Moving) continue;
                if (formation.ResetMovementCarryOnTick)
                {
                    formation.MovementPointCarry = 0;
                    formation.ResetMovementCarryOnTick = false;
                }
                // Once the tick executes, retained progress follows the newly executed heading.
                // Perpendicular turns retain it; a subsequent reversal is measured against this heading.
                formation.MovementCarryLaneDelta = Math.Sign((int)formation.MovementTarget.Lane - (int)formation.Sector.Lane);
                formation.MovementCarryDepthDelta = Math.Sign((int)formation.MovementTarget.Depth - (int)formation.Sector.Depth);
                formation.HasMovementCarryDirection = true;
                int speed = Math.Max(1, formation.MovementPointsPerTick);
                formation.MovementPointCarry += speed;
                formation.MovementTicksRemaining = Math.Max(0,
                    formation.MovementTicksTotal - formation.MovementPointCarry);
                if (formation.MovementPointCarry < formation.MovementTicksTotal) continue;
                formation.MovementPointCarry -= formation.MovementTicksTotal;
                sectors[formation.Sector].Formations.Remove(formation);
                SectorCoord from = formation.Sector; formation.Sector = formation.MovementTarget;
                formation.Moving = false; formation.State = SectorFormationState.Ready;
                formation.ArrivalTick = Tick;
                sectors[formation.Sector].Formations.Add(formation);
                Emit(SectorPresentationEventType.MovementCompleted, formation, null, formation.Sector,
                    Name(formation) + " entered " + formation.Sector + " from " + from);
            }
        }

        private void ResolveStates()
        {
            foreach (SectorFormation formation in formations)
            {
                if (formation.State == SectorFormationState.Destroyed || formation.State == SectorFormationState.Withdrawn ||
                    formation.State == SectorFormationState.Routing) continue;
                if (formation.Strength <= 0)
                { formation.Strength = 0; formation.State = SectorFormationState.Destroyed;
                  Emit(SectorPresentationEventType.Destroyed, formation, null, formation.Sector, Name(formation) + " was destroyed"); }
                else if (formation.Morale <= rules.routMorale)
                { formation.State = SectorFormationState.Routing;
                  Emit(SectorPresentationEventType.Routed, formation, null, formation.Sector, Name(formation) + " routed from " + formation.Sector); }
            }
        }

        private void ResolveBacklineCollapse()
        {
            // Evaluate both sides before changing either one so a simultaneous collapse stays deterministic.
            bool collapseA = ShouldCollapseAfterBacklineLoss(0);
            bool collapseB = ShouldCollapseAfterBacklineLoss(1);
            if (!collapseA && !collapseB) return;
            if (collapseA) RouteRemainingSide(0);
            if (collapseB) RouteRemainingSide(1);
            decisiveCollapseReason = collapseA && collapseB
                ? "Both armies collapsed after their rear positions were overrun"
                : "Side " + SideName(collapseA ? 0 : 1) + " collapsed after its rear position was overrun with substantial losses";
            Log(decisiveCollapseReason);
        }

        private void ResolveEnemyReserveOccupation()
        {
            if (!string.IsNullOrEmpty(decisiveCollapseReason)) return;
            bool routA = OccupationForcesRetreat(0);
            bool routB = OccupationForcesRetreat(1);
            if (!routA && !routB) return;
            if (routA) RouteRemainingSide(0);
            if (routB) RouteRemainingSide(1);
            decisiveCollapseReason = routA && routB
                ? "Both armies retreated after their rear positions were held uncontested"
                : "Side " + SideName(routA ? 0 : 1) + " retreated after its rear position was held uncontested for " +
                  Math.Max(1, rules.uncontestedEnemyReserveTicksToRout) + " sector ticks";
            Log(decisiveCollapseReason);
        }

        private bool OccupationForcesRetreat(int defendingSide)
        {
            BattleDepth rear = defendingSide == 0 ? BattleDepth.SideAReserve : BattleDepth.SideBReserve;
            SectorControl attacker = defendingSide == 0 ? SectorControl.SideB : SectorControl.SideA;
            bool occupied = false;
            foreach (SectorState sector in sectors.Values)
                if (sector.Coordinate.Depth == rear && Control(sector) == attacker) { occupied = true; break; }
            enemyReserveOccupationTicks[defendingSide] = occupied ? enemyReserveOccupationTicks[defendingSide] + 1 : 0;
            return enemyReserveOccupationTicks[defendingSide] >= Math.Max(1, rules.uncontestedEnemyReserveTicksToRout);
        }

        private bool ShouldCollapseAfterBacklineLoss(int side)
        {
            int initial = Math.Max(1, initialStrengthBySide[side]);
            int losses = Math.Max(0, initial - TotalRemainingStrength(side));
            if (losses * 100 < initial * Math.Max(0, rules.backlineCollapseCasualtyPercent)) return false;
            BattleDepth rear = side == 0 ? BattleDepth.SideAReserve : BattleDepth.SideBReserve;
            SectorControl enemyControl = side == 0 ? SectorControl.SideB : SectorControl.SideA;
            foreach (SectorState sector in sectors.Values)
                if (sector.Coordinate.Depth == rear && Control(sector) == enemyControl) return true;
            return false;
        }

        private int TotalRemainingStrength(int side)
        {
            int total = 0;
            foreach (SectorFormation formation in formations)
                if (formation.Side == side && formation.State != SectorFormationState.Destroyed)
                    total += Math.Max(0, formation.Strength);
            return total;
        }

        private void RouteRemainingSide(int side)
        {
            foreach (SectorFormation formation in formations)
            {
                if (formation.Side != side || !formation.Active) continue;
                formation.Moving = false; formation.State = SectorFormationState.Routing;
                Emit(SectorPresentationEventType.Routed, formation, null, formation.Sector,
                    Name(formation) + " fled after the army's rear position was overrun");
            }
        }

        // Intentionally small autonomous prototype AI: contest an enemy-held adjacent sector,
        // and send unengaged cavalry toward open main-line flanks.
        private void RunPrototypeAI()
        {
            foreach (SectorFormation formation in formations)
            {
                if (!formation.Active || formation.Moving || Control(sectors[formation.Sector]) == SectorControl.Contested) continue;
                foreach (SectorCoord neighbour in MovementNeighbours(formation.Sector))
                    if (HasEnemy(sectors[neighbour], formation.Side)) { IssueMove(formation.Id, neighbour); break; }
            }
        }

        private void CheckVictory()
        {
            int a = CountActive(0), b = CountActive(1);
            if (a > 0 && b > 0) return;
            outcome.Finished = true; outcome.WinningSide = a > 0 ? 0 : b > 0 ? 1 : -1;
            outcome.EndReason = !string.IsNullOrEmpty(decisiveCollapseReason) ? decisiveCollapseReason :
                a == 0 && b == 0 ? "Mutual destruction" : "Opposing side has no combat-capable formations";
            PopulateOutcome(); Log("Battle ended: " + outcome.EndReason + "; winner=" + outcome.WinningSide);
        }

        private void FinishByStrength(string reason)
        {
            int a = TotalStrength(0), b = TotalStrength(1);
            outcome.Finished = true; outcome.WinningSide = a == b ? -1 : a > b ? 0 : 1; outcome.EndReason = reason;
            PopulateOutcome(); Log("Battle ended: " + reason + "; winner=" + outcome.WinningSide);
        }

        private void PopulateOutcome()
        {
            outcome.Formations.Clear(); foreach (SectorFormation formation in formations)
                outcome.Formations.Add(new BattleFormationOutcome { FormationId = formation.Id, Side = formation.Side,
                    RemainingStrength = Math.Max(0, formation.Strength), Routed = formation.State == SectorFormationState.Routing });
        }

        public BattleSimulationOutcome GetOutcome() { if (outcome.Formations.Count == 0) PopulateOutcome(); return outcome; }

        public List<SectorDebugState> GetDebugState()
        {
            List<SectorDebugState> result = new List<SectorDebugState>();
            foreach (SectorState sector in OrderedSectors())
            {
                SectorDebugState state = new SectorDebugState { Coordinate = sector.Coordinate, Terrain = sector.Terrain,
                    Control = Control(sector), BaseFrontage = rules.Frontage(sector.Coordinate.Lane, sector.Terrain) };
                foreach (SectorFormation formation in CombatCapable(sector, 0)) state.SideA.Add(formation.Id);
                foreach (SectorFormation formation in CombatCapable(sector, 1)) state.SideB.Add(formation.Id);
                if (state.Control == SectorControl.Contested)
                {
                    FillDebugParticipation(sector, 0, state.ActiveA, state.ReserveA);
                    FillDebugParticipation(sector, 1, state.ActiveB, state.ReserveB);
                    foreach (int side in new[] { 0, 1 }) foreach (SectorCoord sourceCoord in FlankSources(sector.Coordinate))
                    {
                        SectorControl wanted = side == 0 ? SectorControl.SideA : SectorControl.SideB;
                        if (Control(sectors[sourceCoord]) != wanted) continue;
                        List<SectorFormation> source = CombatCapable(sectors[sourceCoord], side);
                        source.RemoveAll(item => item.UsingRangedRole); source.Sort(CompareFormation);
                        int flankCount = Math.Min(rules.flankFrontage, source.Count);
                        if (flankCount > 0)
                        {
                            if (side == 0) { state.FlankFrontageA += flankCount; state.FlankSourcesA.Add(sourceCoord); }
                            else { state.FlankFrontageB += flankCount; state.FlankSourcesB.Add(sourceCoord); }
                        }
                        for (int i = 0; i < flankCount; i++)
                            state.FlankAttackers.Add(Name(source[i]) + " from " + sourceCoord);
                    }
                }
                foreach (SectorFormation ranged in formations)
                {
                    if (!ranged.Active || !ranged.Ranged || ranged.Moving || ranged.Ammunition == 0 ||
                        Control(sectors[ranged.Sector]) == SectorControl.Contested || ranged.Side == 0 && state.SideB.Count == 0 ||
                        ranged.Side == 1 && state.SideA.Count == 0) continue;
                    if (SectorDistance(ranged.Sector, sector.Coordinate) <= Math.Max(1, rules.rangedAdjacentRange))
                        state.RangedSupporters.Add(Name(ranged) + " from " + ranged.Sector);
                }
                result.Add(state);
            }
            return result;
        }

        public List<SectorFormationPresentationState> GetPresentationState()
        {
            Dictionary<int, SectorFormationRole> roles = new Dictionary<int, SectorFormationRole>();
            Dictionary<int, SectorCoord> targets = new Dictionary<int, SectorCoord>();
            foreach (SectorFormation formation in formations) roles[formation.Id] = formation.Moving
                ? SectorFormationRole.Moving : formation.State == SectorFormationState.Routing
                    ? SectorFormationRole.Routing : SectorFormationRole.Idle;
            foreach (SectorState sector in OrderedSectors())
            {
                if (Control(sector) != SectorControl.Contested) continue;
                foreach (int side in new[] { 0, 1 })
                {
                    List<SectorFormation> all = OrderedParticipants(sector, side, false);
                    int frontage = FrontageForSide(sector, side, all);
                    for (int i = 0; i < all.Count; i++) roles[all[i].Id] = i < frontage
                        ? SectorFormationRole.BaseFrontage : SectorFormationRole.Supporting;
                }
            }
            foreach (KeyValuePair<int, SectorCoord> pair in presentationFlankTargets)
            {
                roles[pair.Key] = presentationRearAttackers.Contains(pair.Key)
                    ? SectorFormationRole.RearFlankAttacker : SectorFormationRole.FlankAttacker;
                targets[pair.Key] = pair.Value;
            }
            foreach (SectorFormation ranged in formations)
            {
                if (!ranged.Active || ranged.Moving || !ranged.Ranged || ranged.Ammunition == 0 ||
                    Control(sectors[ranged.Sector]) == SectorControl.Contested) continue;
                foreach (SectorCoord candidate in SectorsInRange(ranged.Sector, Math.Max(1, rules.rangedAdjacentRange)))
                    if (Control(sectors[candidate]) == SectorControl.Contested && HasEnemy(sectors[candidate], ranged.Side))
                    { roles[ranged.Id] = SectorFormationRole.RangedSupport; targets[ranged.Id] = candidate; break; }
            }
            List<SectorFormationPresentationState> result = new List<SectorFormationPresentationState>();
            foreach (SectorFormation formation in formations)
            {
                SectorCoord target = formation.Moving ? formation.MovementTarget :
                    targets.TryGetValue(formation.Id, out SectorCoord purpose) ? purpose : formation.Sector;
                result.Add(new SectorFormationPresentationState { FormationId = formation.Id, Side = formation.Side,
                    Unit = formation.Source, DisplayName = formation.Combat != null ? formation.Combat.DisplayName : formation.Source.name,
                    Sector = formation.Sector, TargetSector = target, Role = roles[formation.Id], State = formation.State,
                    Strength = formation.Strength, MaximumStrength = formation.Combat != null ? formation.Combat.Strength : formation.Strength,
                    Ammunition = formation.Ammunition, Morale = formation.Morale, Exhaustion = formation.Exhaustion,
                    MovementTicksRemaining = formation.MovementTicksRemaining, MovementTicksTotal = formation.MovementTicksTotal,
                    MovementProgress = formation.Moving && formation.MovementTicksTotal > 0
                        ? 1f - (float)formation.MovementTicksRemaining / formation.MovementTicksTotal : 1f });
            }
            return result;
        }

        private void FillDebugParticipation(SectorState sector, int side, List<int> active, List<int> reserve)
        {
            List<SectorFormation> all = OrderedParticipants(sector, side, false);
            int frontage = FrontageForSide(sector, side, all);
            for (int i = 0; i < all.Count; i++) (i < frontage ? active : reserve).Add(all[i].Id);
        }

        public string GetDebugText()
        {
            StringBuilder text = new StringBuilder("Sector battle ").Append(request != null ? request.BattleId : string.Empty)
                .Append(" tick ").Append(Tick).Append('\n');
            foreach (SectorDebugState state in GetDebugState())
            {
                text.Append(state.Coordinate).Append(" | ").Append(state.Terrain).Append(" | ").Append(state.Control)
                    .Append(" | frontage ").Append(state.BaseFrontage).Append('\n');
                text.Append(" A: ").Append(string.Join(",", state.SideA)).Append(" active[").Append(string.Join(",", state.ActiveA))
                    .Append("] reserve[").Append(string.Join(",", state.ReserveA)).Append("]\n");
                text.Append(" B: ").Append(string.Join(",", state.SideB)).Append(" active[").Append(string.Join(",", state.ActiveB))
                    .Append("] reserve[").Append(string.Join(",", state.ReserveB)).Append("]\n");
                if (state.FlankAttackers.Count > 0) text.Append(" flank: ").Append(string.Join("; ", state.FlankAttackers)).Append('\n');
            }
            int first = Math.Max(0, events.Count - 20); for (int i = first; i < events.Count; i++) text.Append(events[i]).Append('\n');
            return text.ToString();
        }

        public ulong ComputeHash()
        {
            ulong hash = 1469598103934665603UL; Hash(ref hash, Tick);
            Hash(ref hash, enemyReserveOccupationTicks[0]); Hash(ref hash, enemyReserveOccupationTicks[1]);
            foreach (SectorFormation formation in formations)
            { Hash(ref hash, formation.Id); Hash(ref hash, formation.Side); Hash(ref hash, formation.Strength); Hash(ref hash, formation.Morale);
              Hash(ref hash, formation.Exhaustion); Hash(ref hash, (int)formation.Sector.Lane); Hash(ref hash, (int)formation.Sector.Depth);
              Hash(ref hash, (int)formation.State); Hash(ref hash, formation.ArrivalTick); Hash(ref hash, formation.MovementTicksRemaining);
              Hash(ref hash, formation.MovementPointCarry); Hash(ref hash, formation.MovementPointsPerTick);
              Hash(ref hash, formation.HasMovementCarryDirection ? 1 : 0); Hash(ref hash, formation.MovementCarryLaneDelta);
              Hash(ref hash, formation.MovementCarryDepthDelta); Hash(ref hash, formation.ResetMovementCarryOnTick ? 1 : 0); }
            return hash;
        }

        private void CreateGrid()
        {
            sectors.Clear();
            foreach (BattleLane lane in Enum.GetValues(typeof(BattleLane))) foreach (BattleDepth depth in Enum.GetValues(typeof(BattleDepth)))
            { SectorCoord coordinate = new SectorCoord(lane, depth); sectors[coordinate] = new SectorState { Coordinate = coordinate, Terrain = SectorTerrain.OpenPlain }; }
        }
        private List<SectorState> OrderedSectors() { List<SectorState> result = new List<SectorState>(sectors.Values); result.Sort((a,b) => a.Coordinate.CompareTo(b.Coordinate)); return result; }
        private List<SectorFormation> CombatCapable(SectorState sector, int side) => sector.Formations.FindAll(item => item.Active && item.Side == side);
        private List<SectorFormation> DirectParticipants(SectorState sector, int side)
        {
            List<SectorFormation> result = OrderedParticipants(sector, side, true);
            int frontage = FrontageForSide(sector, side, result);
            if (result.Count > frontage) result.RemoveRange(frontage, result.Count - frontage);
            return result;
        }
        private List<SectorFormation> OrderedParticipants(SectorState sector, int side, bool excludeArrivals)
        {
            List<SectorFormation> result = CombatCapable(sector, side);
            result.RemoveAll(item => item.Moving || excludeArrivals && item.ArrivalTick == Tick);
            result.Sort((a, b) =>
            {
                if (sector.Terrain == SectorTerrain.Forest)
                {
                    int specialist = TerrainSpecialist(b, SectorTerrain.Forest).CompareTo(TerrainSpecialist(a, SectorTerrain.Forest));
                    if (specialist != 0) return specialist;
                }
                return CompareFormation(a, b);
            });
            return result;
        }
        private int FrontageForSide(SectorState sector, int side, List<SectorFormation> available = null)
        {
            int frontage = rules.Frontage(sector.Coordinate.Lane, sector.Terrain);
            if (sector.Terrain != SectorTerrain.Forest) return frontage;
            List<SectorFormation> candidates = available ?? CombatCapable(sector, side);
            int specialists = 0;
            for (int i = 0; i < candidates.Count; i++)
                if (TerrainSpecialist(candidates[i], SectorTerrain.Forest)) specialists++;
            SectorTerrainRule forest = rules.Terrain(SectorTerrain.Forest);
            int recoverablePenalty = forest != null ? Math.Max(0, -forest.frontageModifier) : 0;
            return frontage + Math.Min(recoverablePenalty, specialists);
        }
        private static int CompareFormation(SectorFormation a, SectorFormation b)
        { int ranged = a.UsingRangedRole.CompareTo(b.UsingRangedRole); return ranged != 0 ? ranged : a.Id.CompareTo(b.Id); }
        private SectorControl Control(SectorState sector)
        { bool a = sector.Formations.Exists(item => item.Active && item.Side == 0), b = sector.Formations.Exists(item => item.Active && item.Side == 1); return a && b ? SectorControl.Contested : a ? SectorControl.SideA : b ? SectorControl.SideB : SectorControl.Empty; }
        private bool HasEnemy(SectorState sector, int side) => sector.Formations.Exists(item => item.Active && item.Side != side);
        private int CountActive(int side) => formations.FindAll(item => item.Active && item.Side == side).Count;
        private int TotalStrength(int side) { int result = 0; foreach (SectorFormation item in formations) if (item.Active && item.Side == side) result += item.Strength; return result; }
        private static string Name(SectorFormation formation) => formation.Combat.DisplayName + " #" + formation.Id;
        private static string SideName(int side) => side == 0 ? "A" : "B";
        private static bool HasTag(SectorFormation formation, string tag)
        { if (formation == null || formation.Source == null || formation.Source.flaglist == null) return false; string normalized = tag.Replace(" ", "").Replace("_", ""); return formation.Source.flaglist.Exists(value => value != null && value.Replace(" ", "").Replace("_", "").Equals(normalized, StringComparison.OrdinalIgnoreCase)); }
        private static bool TerrainSpecialist(SectorFormation formation, SectorTerrain terrain)
        {
            if (terrain == SectorTerrain.Forest)
                return formation.Combat.ForestImmune || HasTag(formation, "Forester");
            if (terrain == SectorTerrain.ShallowRiver) return HasTag(formation, "Aquatic");
            if (terrain == SectorTerrain.Mountain || terrain == SectorTerrain.RockyGround)
                return HasTag(formation, "Mountaineer");
            return false;
        }
        private List<SectorCoord> FlankSources(SectorCoord target)
        { List<SectorCoord> result = new List<SectorCoord>(); int lane = (int)target.Lane; if (lane > 0) result.Add(new SectorCoord((BattleLane)(lane - 1), target.Depth)); if (lane < 4) result.Add(new SectorCoord((BattleLane)(lane + 1), target.Depth)); return result; }
        private List<SectorCoord> MovementNeighbours(SectorCoord source)
        { List<SectorCoord> result = FlankSources(source); int depth = (int)source.Depth; if (depth > 0) result.Add(new SectorCoord(source.Lane, (BattleDepth)(depth - 1))); if (depth < 4) result.Add(new SectorCoord(source.Lane, (BattleDepth)(depth + 1))); result.Sort(); return result; }
        private bool MovementAdjacent(SectorCoord a, SectorCoord b) => Math.Abs((int)a.Lane - (int)b.Lane) + Math.Abs((int)a.Depth - (int)b.Depth) == 1;
        private static int SectorDistance(SectorCoord a, SectorCoord b) =>
            Math.Abs((int)a.Lane - (int)b.Lane) + Math.Abs((int)a.Depth - (int)b.Depth);
        private List<SectorCoord> SectorsInRange(SectorCoord source, int range)
        {
            List<SectorCoord> result = new List<SectorCoord>();
            foreach (SectorCoord candidate in sectors.Keys)
                if (!candidate.Equals(source) && SectorDistance(source, candidate) <= range) result.Add(candidate);
            result.Sort();
            return result;
        }
        private void Log(string message) => events.Add(new SectorCombatEvent { Tick = Tick, Message = message });
        private void Emit(SectorPresentationEventType type, SectorFormation formation, SectorFormation target,
            SectorCoord sector, string message) => events.Add(new SectorCombatEvent { Tick = Tick, Type = type,
                FormationId = formation != null ? formation.Id : -1, TargetFormationId = target != null ? target.Id : -1,
                Sector = sector, Message = message });
        private void LogOnce(string message) { if (events.Count == 0 || events[events.Count - 1].Tick != Tick || events[events.Count - 1].Message != message) Log(message); }
        private static void Hash(ref ulong hash, int value) { unchecked { hash ^= (uint)value; hash *= 1099511628211UL; } }
    }
}
