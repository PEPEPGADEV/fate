using System;

namespace Fbt.Core
{
    public static partial class TalentCatalog
    {
        /// <summary>
        /// Lancelot's tree is a lake: above the water «Чёрный зверь» with the talents of bare hands, below it, in the reflection, «Рыцарь-вор».
        /// Head and chest of each knight are his red, the shoulders the yellows, arms and legs the whites.
        /// </summary>
        public static readonly TalentNodeDef[] LancelotTree =
        {
            new TalentNodeDef(LancelotTalents.HeavyHand, "lancelot_white_1", TalentTier.White, 1, Array.Empty<int>(), 0.411f, 0.725f),
            new TalentNodeDef(LancelotTalents.BlackPlate, "lancelot_white_2", TalentTier.White, 1, Array.Empty<int>(), 0.415f, 0.411f),
            new TalentNodeDef(LancelotTalents.LongCables, "lancelot_white_3", TalentTier.White, 1, Array.Empty<int>(), 0.601f, 0.305f),
            new TalentNodeDef(LancelotTalents.LivingVeins, "lancelot_white_4", TalentTier.White, 1, Array.Empty<int>(), 0.405f, 0.616f),
            new TalentNodeDef(LancelotTalents.ColdEye, "lancelot_white_5", TalentTier.White, 1, Array.Empty<int>(), 0.589f, 0.740f),
            new TalentNodeDef(LancelotTalents.BeastGrip, "lancelot_white_6", TalentTier.White, 1, Array.Empty<int>(), 0.398f, 0.299f),
            new TalentNodeDef(LancelotTalents.BlackerThanBlack, "lancelot_white_7", TalentTier.White, 1, Array.Empty<int>(), 0.584f, 0.411f),
            new TalentNodeDef(LancelotTalents.FullMagazine, "lancelot_white_8", TalentTier.White, 1, Array.Empty<int>(), 0.594f, 0.616f),

            new TalentNodeDef(LancelotTalents.ThiefDebt, "lancelot_yellow_1", TalentTier.Yellow, 1, Array.Empty<int>(), 0.403f, 0.846f, NoExclusiveGroup),
            new TalentNodeDef(LancelotTalents.EternalMastery, "lancelot_yellow_2", TalentTier.Yellow, 1, Array.Empty<int>(), 0.597f, 0.846f, NoExclusiveGroup),
            new TalentNodeDef(LancelotTalents.Unchained, "lancelot_yellow_3", TalentTier.Yellow, 1, Array.Empty<int>(), 0.403f, 0.195f, NoExclusiveGroup),
            new TalentNodeDef(LancelotTalents.HurlPrey, "lancelot_yellow_4", TalentTier.Yellow, 1, Array.Empty<int>(), 0.597f, 0.195f, NoExclusiveGroup),

            new TalentNodeDef(LancelotTalents.KnightThief, "lancelot_red_thief", TalentTier.Red, 1, Array.Empty<int>(), 0.500f, 0.847f, RedGroup),
            new TalentNodeDef(LancelotTalents.BlackBeast, "lancelot_red_beast", TalentTier.Red, 1, Array.Empty<int>(), 0.500f, 0.189f, RedGroup),
        };
    }
}
