using System;
using System.Collections.Generic;
using CyberCasino.GuestBehavior;

namespace DealerPrototype
{
    // Fictional equipment effects; every result is sampled from actual six-face arrays.
    [Serializable]
    public sealed class DiceTableGame
    {
        internal static readonly IReadOnlyList<int> Price = Array.AsReadOnly(new[] { 0, 6, 10, 15, 12 });

        public int[] dice = {1, 1, 1}, equipment = {0, 0, 0}, cash = {240, 800, 360}, stakes = {0, 0, 0};
        public bool[] big = {false, true, false};
        public int house = 10000, round, net, allyWins, visitors = 2;
        public bool rolled, settled = true, failed, allySignal, cupCovered;
        public int[] sleeve = {0,0,0};
        public float seconds = 20, alert;
        public int shakes, digitalChanges;
        public int[] programmed = {0,0,0};
        public int[] mechanicalMin={1,1,1}, mechanicalMax={6,6,6};
        public int[] initialCash = {240,800,360}, wins={0,0,0}, losses={0,0,0}, willingness={85,80,80}, persuasion={0,0,0};
        public bool[] left={false,false,false};
        public int[] reserveStock={0,0,0,0,0};
        public bool testKitGranted;
        public int visitProfit, profitGoal=200;
        public string visitEnd="";
        public bool ReceptionEnded { get { return !string.IsNullOrEmpty(visitEnd); } }
        public static readonly WagerTraits[] Traits={WagerTraits.Gambler|WagerTraits.Trusting,WagerTraits.Bold|WagerTraits.Greedy,WagerTraits.Cautious|WagerTraits.Miser};
        public bool betting;
        public float betDelay;
        public int encouragement;
        public bool replacementUsed;
        public int cupStyle;
        [NonSerialized] internal float SkillExposureMultiplier = 1f;

        public bool PlaceBet(int guest, bool onBig)
        {
            if (!betting || guest < 0 || guest >= visitors || cash[guest] <= 0 || stakes[guest] > 0 || left[guest])
                return false;
            stakes[guest] = GuestWagerEconomy.Recommend(initialCash[guest],cash[guest],cash[guest]-initialCash[guest],losses[guest],wins[guest],willingness[guest],Traits[guest],5,persuasion[guest]);
            if(stakes[guest]<=0)return false;
            big[guest] = onBig;
            cash[guest] -= stakes[guest];
            house += stakes[guest];
            bool done = true;
            for (int i = 0; i < visitors; i++)
                if (!left[i] && cash[i] > 0 && stakes[i] == 0)
                    done = false;
            if (done)
                betting = false;
            return true;
        }

        public int nudges;
        public string roundId = "", message = "";
        readonly Random random;
        public DiceTableGame(): this(Environment.TickCount)
        {
        }

        public DiceTableGame(int seed)
        {
            random = new Random(seed);
        }

        public static readonly int[][] Faces = {new[]{1, 2, 3, 4, 5, 6}, new[]{3, 4, 5, 3, 4, 5}, new[]{1, 2, 3, 4, 5, 6}, new[]{1, 2, 3, 4, 5, 6}, new[]{1, 2, 3, 4, 5, 6}};
        // 0 normal; 1 repeated faces; 2 weighted; 3 mechanical; 4 digital telemetry.
        public bool Equip(int slot, int type)
        {
            if (!settled || slot < 0 || slot > 2 || type < 0 || type > 4)
                return false;
            equipment[slot] = type;
            return true;
        }

        public bool BeginBetting()
        {
            if (!settled || ReceptionEnded || house < 240)
                return false;
            bool funded = false;
            for (int i = 0; i < visitors; i++)
                if (!left[i] && cash[i] > 0)
                    funded = true;
            if (!funded)
                return false;
            bool wasFailed = failed;
            round++;
            roundId = Guid.NewGuid().ToString("N");
            settled = rolled = failed = allySignal = cupCovered = false;
            betting = true;
            Array.Clear(persuasion,0,3);
            betDelay = 2.5f; encouragement = 0; replacementUsed = false;
            seconds = 20;
            nudges = 0;
            shakes = digitalChanges = 0;
            Array.Clear(programmed,0,programmed.Length);
            mechanicalMin=new[]{1,1,1};mechanicalMax=new[]{6,6,6};
            net = 0;
            alert = Math.Max(0, (wasFailed ? 40 : alert) - 8);
            Array.Clear(stakes, 0, stakes.Length);
            SampleDice();
            message = "";
            return true;
        }

        internal bool CanSignal { get { return !betting && !settled && !rolled && !allySignal && stakes[0] > 0; } }
        public bool Signal() { return Signal(false); }

        internal bool Signal(bool realTime)
        {
            if (!CanSignal) return false;
            allySignal = true;
            // An ally can distract observers, never rewrite a locked wager.
            alert = Math.Max(0, alert - 6);
            if (!realTime) seconds = Math.Max(0, seconds - 1);
            return true;
        }

        public int Total
        {
            get
            {
                return dice[0] + dice[1] + dice[2];
            }
        }

        public bool Triple
        {
            get
            {
                return dice[0] == dice[1] && dice[1] == dice[2];
            }
        }

        public bool Shake()
        {
            if (betting || settled || rolled || seconds < 1)
                return false;
            cupCovered = true;
            for(int i=0;i<3;i++)if(equipment[i]==3&&programmed[i]==0){mechanicalMin[i]=1;mechanicalMax[i]=6;}
            SampleDice();
            shakes++;
            seconds -= 1;
            alert += 2;
            return true;
        }

        void SampleDice()
        {
            for (int i = 0; i < dice.Length; i++) SampleDie(i);
        }

        void SampleDie(int index)
        {
            int type = equipment[index];
            int face = Faces[type][random.Next(6)];
            dice[index] = (type == 3 || type == 4) && programmed[index] > 0 ? programmed[index] :
                type == 2 && random.NextDouble() < .5 ? 6 : face;
        }

        public const float MechanicalAdjustTime=2, DigitalAdjustTime=2;
        public const float MechanicalAdjustExposure=4, DigitalAdjustExposure=6;
        public bool SetDigital(int slot, int value) { return SetDigital(slot, value, false); }

        internal bool SetDigital(int slot, int value, bool realTime)
        {
            if (betting || settled || rolled || slot < 0 || slot > 2 || equipment[slot] != 4 || value < 1 || value > 6 || seconds <= 0 || (!realTime && seconds < DigitalAdjustTime) || dice[slot] == value)
                return false;
            dice[slot] = value;
            programmed[slot] = value;
            if (!realTime) seconds -= DigitalAdjustTime;
            alert += DigitalAdjustExposure * SkillExposureMultiplier;
            digitalChanges++;
            return true;
        }

        public bool Roll()
        {
            if (betting || settled || rolled)
                return false;
            rolled = true;
            seconds = Math.Max(0, seconds - 1);
            return true;
        }

        public bool Nudge(int slot, int direction) { return Nudge(slot, direction, false); }

        internal bool Nudge(int slot, int direction, bool realTime)
        {
            if (rolled || betting || settled || slot < 0 || slot > 2 || equipment[slot] != 3 || direction == 0 || seconds <= 0 || (!realTime && seconds < MechanicalAdjustTime))
                return false;
            int sign=Math.Sign(direction);
            int low=!cupCovered?dice[slot]:mechanicalMin[slot];
            int high=!cupCovered?dice[slot]:mechanicalMax[slot];
            bool unknown=low!=high;
            int next = Math.Max(1, Math.Min(6, dice[slot] + sign));
            if(next==dice[slot]&&!unknown)return false;
            // A blind attempt has the same cost even at a hidden boundary; it cannot act as a sensor.
            mechanicalMin[slot]=Math.Max(1,Math.Min(6,low+sign));
            mechanicalMax[slot]=Math.Max(1,Math.Min(6,high+sign));
            dice[slot] = next;
            programmed[slot] = next;
            nudges++;
            if (!realTime) seconds -= MechanicalAdjustTime;
            alert += MechanicalAdjustExposure * SkillExposureMultiplier;
            return true;
        }

        public bool Encourage(int guest)
        {
            if (!betting || guest < 0 || guest >= visitors || stakes[guest] != 0 || encouragement >= 2) return false;
            persuasion[guest]++; encouragement++; alert += 2 * SkillExposureMultiplier; return true;
        }

        // Replacement is an attempted sleight, not a free loadout change.
        public bool ReplaceDie(int slot, int type, float marker)
        {
            if (settled || rolled || shakes > 0 || replacementUsed || slot < 0 || slot > 2 || type < 0 || type > 4 || float.IsNaN(marker) || marker < 0 || marker > 1) return false;
            replacementUsed = true;
            float miss = Math.Abs(marker - .5f);
            if (miss > .32f) { alert = 40; failed = true; visitEnd="caught"; message = "INSPECTION"; for(int i=0;i<stakes.Length;i++){cash[i]+=stakes[i];house-=stakes[i];stakes[i]=0;} net=0; settled=true; betting=false; return true; }
            equipment[slot] = type; programmed[slot] = 0; mechanicalMin[slot]=1;mechanicalMax[slot]=6;
            alert += (miss <= .14f ? 1 : 14) * SkillExposureMultiplier;
            SampleDie(slot); return true;
        }

        public bool SwapSleeve(int reserve, int target, float marker) {
            if (betting || reserve<0 || reserve>=3 || sleeve==null || sleeve.Length!=3) return false;
            int previous=equipment[target<0||target>2?0:target];
            if(!ReplaceDie(target,sleeve[reserve],marker))return false;
            if(!failed)sleeve[reserve]=previous;
            return true;
        }

        internal void ReportFailedSleight(float exposure, bool consumedSwap)
        {
            if (betting || rolled || settled) return;
            if (consumedSwap) replacementUsed = true;
            alert += exposure * SkillExposureMultiplier;
        }

        public void GrantTestKit(){
            if(testKitGranted)return;
            equipment=new[]{0,0,0};sleeve=new[]{1,2,3};reserveStock=new[]{0,0,0,0,1};testKitGranted=true;
        }
        public bool SelectReserve(int slot,int type){
            if(slot<0||slot>2||type<0||type>4||!settled&&(!betting&&shakes>0||rolled))return false;
            int old=sleeve[slot];if(old==type)return true;
            if(type>0&&reserveStock[type]<=0)return false;
            if(old>0)reserveStock[old]++;
            if(type>0)reserveStock[type]--;
            sleeve[slot]=type;return true;
        }
        public void NewReception(){
            if(!ReceptionEnded)return;
            cash=(int[])initialCash.Clone();wins=new int[3];losses=new int[3];left=new bool[3];willingness=new[]{85,80,80};visitProfit=0;visitEnd="";settled=true;rolled=false;alert=0;
        }
        void AssessGuests(){
            visitProfit+=net;
            for(int i=0;i<visitors;i++)if(stakes[i]>0){
                if(GuestWon(i)){wins[i]++;losses[i]=0;willingness[i]=GuestWagerEconomy.AfterWin(willingness[i],Traits[i]);}
                else{losses[i]++;wins[i]=0;willingness[i]=Math.Max(i==0?25:20,willingness[i]-(i==0?8:20));}
                left[i]=GuestWagerEconomy.ShouldLeave(initialCash[i],cash[i],losses[i],wins[i],Traits[i]);
                if(left[i])visitEnd="departure";
            }
            if(visitProfit>=profitGoal)visitEnd="profit";
        }

        public void Tick(float dt)
        {
            if (dt < 0 || float.IsNaN(dt) || float.IsInfinity(dt))
                throw new ArgumentException();
            if (settled) return;
            if (betting)
            {
                betDelay -= dt;
                if (betDelay <= 0) {
                    for (int i = 0; i < visitors; i++) if (!left[i] && cash[i] > 0 && stakes[i] == 0) { PlaceBet(i, random.NextDouble() < .5); break; }
                    betDelay = 1.4f;
                }
                return;
            }
            seconds = Math.Max(0, seconds - dt);
            if (seconds == 0)
            {
                if (!rolled)
                    Roll();
                Settle();
            }
        }

        public int? KnownPoint(int slot){
            if(slot<0||slot>2)return null;
            if(!cupCovered||rolled||equipment[slot]==4)return dice[slot];
            if(equipment[slot]==3&&programmed[slot]>0&&mechanicalMin[slot]==mechanicalMax[slot])return mechanicalMin[slot];
            return null;
        }

        public int PreviewNet
        {
            get
            {
                int n = 0;
                for (int i = 0; i < 3; i++)
                    n += stakes[i] - (GuestWon(i) ? stakes[i] * 2 : 0);
                return n;
            }
        }

        internal bool GuestWon(int guest)
        {
            return stakes[guest] > 0 && !Triple && big[guest] == (Total >= 11);
        }

        internal bool AnyGuestWon
        {
            get { return GuestWon(0) || GuestWon(1) || GuestWon(2); }
        }

        public bool Settle()
        {
            if (settled || !rolled)
                return false;
            net = 0;
            bool allyWon = false;
            for (int i = 0; i < 3; i++)
            {
                bool won = GuestWon(i);
                int payout = won ? stakes[i] * 2 : 0;
                cash[i] += payout;
                house -= payout;
                net += stakes[i] - payout;
                if (i == 0)
                    allyWon = won;
            }

            if (allyWon && allySignal)
            {
                allyWins++;
                if (allyWins >= 2)
                    visitors = 3;
            }
            else
                allyWins = 0;
            AssessGuests();
            failed = failed || alert >= 80;
            if (failed)
            {
                visitEnd="caught";
                alert = 40;
                message = "INSPECTION";
            }

            settled = true;
            return true;
        }

        public int Funds
        {
            get
            {
                return house + cash[0] + cash[1] + cash[2];
            }
        }
    }
}
