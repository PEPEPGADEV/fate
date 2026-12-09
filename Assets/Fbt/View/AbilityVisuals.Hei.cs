using Fbt.Core;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        static readonly AbilityVisual HeiD = new AbilityVisual
        {
            Title = "Маска Контрактора",
            Describe = _ => DescriptionBlocks.Create()
                .Summary("Скрывает полосу здоровья Хэя от противников: враги видят вместо неё знак вопроса «?».")
                .Stat("Видимость", $"{DescriptionBlocks.Guard("Хэй и союзники")} видят здоровье как обычно · {DescriptionBlocks.Ctrl("враги")} видят «?»")
                .ToString(),
        };

        static readonly AbilityVisual HeiQ = new AbilityVisual
        {
            Title = "Электрический кинжал",
            Clip = "spell_1",
            Rate = 2.60f,
            Tail = 0.24f,
            PlayOutRate = 1.60f,
            Describe = a => a is Core.HeiQ q
                ? DescriptionBlocks.Create()
                    .Summary("Бросает заряженный электричеством кинжал по прямой до первого врага или препятствия.")
                    .Stat("Дальность и скорость", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(q.Range, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(q.Speed, "0"))} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(q.HitRadius, "0"))}")
                    .Note("Попадание пока без урона и эффектов (прототип для полигона).")
                    .ToString()
                : null,
        };

        static readonly AbilityVisual HeiW = new AbilityVisual
        {
            Title = "Трос",
            RejectReason = (sim, hero, _, ability) =>
                ability is Core.HeiW w && !w.IsWireAttached && !sim.Wtf && w.Charges <= 0 ? "НЕТ ЗАРЯДОВ" : null,
            Describe = a => a is Core.HeiW w
                ? DescriptionBlocks.Create()
                    .Summary("После короткого замаха бросает стальной трос с кинжалом в стену, фонарь или крышу и с нарастающим ускорением подтягивается к опоре; при отцеплении сохраняет всю 3D-скорость в свободном полёте и приземляется с инерцией.")
                    .Stat("Дальность и заряды", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(w.MaxRange, "0"))} · зарядов {DescriptionBlocks.Val(w.MaxCharges.ToString())} · восстановление {DescriptionBlocks.Sec(w.ChargeRestoreTime, "0.#")}")
                    .Stat("Полёт", $"разгон {DescriptionBlocks.Val(DescriptionBlocks.Num(w.StartPullSpeed, "0"))} → {DescriptionBlocks.Val(DescriptionBlocks.Num(w.MaxPullSpeed, "0"))} · ускорение {DescriptionBlocks.Val(DescriptionBlocks.Num(w.PullAccel, "0"))}/с²")
                    .Note("Повторное W по другой опоре в воздухе перецепляет трос мгновенно с сохранением текущей скорости; W в пустоту отпускает трос раньше, а ПКМ в полёте плавно меняет направление планирования.")
                    .ToString()
                : null,
        };
    }
}
