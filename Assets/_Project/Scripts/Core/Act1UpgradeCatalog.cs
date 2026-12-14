using System;

namespace TribunalDasAlmas.Core
{
    /// <summary>
    /// As 5 linhas progressivas de upgrade do Setor de Triagem 7 (2 níveis por linha).
    /// O Nível 2 de cada linha só fica disponível para compra após o Nível 1 estar adquirido.
    /// </summary>
    public enum UpgradeLineId
    {
        Expediente = 0,
        DespachoCarimbos = 1,
        BalancaPesar = 2,
        TintaReveladora = 3,
        CabineSanidade = 4
    }

    /// <summary>
    /// Definição imutável de um nível específico (Nv 1 ou Nv 2) de uma linha de upgrade.
    /// </summary>
    public readonly struct UpgradeTierDef
    {
        public readonly UpgradeLineId LineId;
        public readonly int Level;
        public readonly string LineTitle;
        public readonly string Name;
        public readonly string EffectDescription;
        public readonly int CostCredits;
        public readonly int UnlockAfterCompletedDay;

        public UpgradeTierDef(
            UpgradeLineId lineId,
            int level,
            string lineTitle,
            string name,
            string effectDescription,
            int costCredits,
            int unlockAfterCompletedDay)
        {
            LineId = lineId;
            Level = level;
            LineTitle = lineTitle;
            Name = name;
            EffectDescription = effectDescription;
            CostCredits = costCredits;
            UnlockAfterCompletedDay = unlockAfterCompletedDay;
        }
    }

    /// <summary>
    /// Configuração de desbloqueio de ferramentas, diretrizes e título de cada um dos 5 dias do Ato I.
    /// </summary>
    public readonly struct Act1DayConfig
    {
        public readonly int DayNumber;
        public readonly bool UnlockScale;
        public readonly bool UnlockInk;
        public readonly bool UnlockIntercom;
        public readonly bool ActivateSpecialDirective;
        public readonly string Title;

        public Act1DayConfig(
            int dayNumber,
            bool unlockScale,
            bool unlockInk,
            bool unlockIntercom,
            bool activateSpecialDirective,
            string title)
        {
            DayNumber = dayNumber;
            UnlockScale = unlockScale;
            UnlockInk = unlockInk;
            UnlockIntercom = unlockIntercom;
            ActivateSpecialDirective = activateSpecialDirective;
            Title = title;
        }
    }

    /// <summary>
    /// Catálogo central das regras econômicas, tabela de multas progressivas,
    /// matriz de 5 dias e upgrades progressivos de 2 níveis do Bloco 7B.
    /// </summary>
    public static class Act1UpgradeCatalog
    {
        public const int MaxAct1Days = 5;
        public const int MaxDailyErrorLamps = 5;
        public const float DefaultShiftDurationSeconds = 135f;

        public const int BaseCorrectRewardCredits = 15;
        public const int DailyPermanenceTaxCredits = 20;
        public const int StreakThreshold = 3;
        public const int BaseStreakBonusCredits = 5;
        public const int FastDryPadExtraStreakBonusCredits = 5;
        public const int BribeRewardCredits = 25;
        public const int LucidityFragmentCost = 25;
        public const int MaxLucidityLevel = 2;

        public static readonly UpgradeLineId[] OrderedLines =
        {
            UpgradeLineId.Expediente,
            UpgradeLineId.DespachoCarimbos,
            UpgradeLineId.BalancaPesar,
            UpgradeLineId.TintaReveladora,
            UpgradeLineId.CabineSanidade
        };

        /// <summary>
        /// Retorna a multa progressiva diária para o erro de número <paramref name="dailyErrorNumber"/>:
        /// 1º erro = 0 CR (Advertência), 2º = 5 CR, 3º = 10 CR, 4º = 20 CR, 5º+ = 30 CR.
        /// </summary>
        public static int GetProgressiveFineForError(int dailyErrorNumber)
        {
            if (dailyErrorNumber <= 1) return 0;
            if (dailyErrorNumber == 2) return 5;
            if (dailyErrorNumber == 3) return 10;
            if (dailyErrorNumber == 4) return 20;
            return 30;
        }

        /// <summary>
        /// Retorna a configuração oficial de ferramentas e tema de um dia do Ato I (1 a 5).
        /// </summary>
        public static Act1DayConfig GetDayConfig(int day)
        {
            switch (day)
            {
                case 1:
                    return new Act1DayConfig(1, unlockScale: false, unlockInk: false, unlockIntercom: false, activateSpecialDirective: false, "BASE — CRUZAMENTO DOCUMENTAL");
                case 2:
                    return new Act1DayConfig(2, unlockScale: true, unlockInk: false, unlockIntercom: false, activateSpecialDirective: false, "BALANÇA DO PESAR & RELÍQUIAS");
                case 3:
                    return new Act1DayConfig(3, unlockScale: true, unlockInk: true, unlockIntercom: false, activateSpecialDirective: false, "TINTA REVELADORA");
                case 4:
                    return new Act1DayConfig(4, unlockScale: true, unlockInk: true, unlockIntercom: true, activateSpecialDirective: true, "INTERFONE & PORTARIA 07-D");
                case 5:
                default:
                    return new Act1DayConfig(5, unlockScale: true, unlockInk: true, unlockIntercom: true, activateSpecialDirective: true, "AUDITORIA GERAL — ARQUIVO 1968");
            }
        }

        /// <summary>
        /// Informa se o Nível 1 desta linha de upgrade já aparece na loja ao fim do <paramref name="completedDay"/>.
        /// </summary>
        public static bool IsLineUnlockedAfterDay(UpgradeLineId lineId, int completedDay)
        {
            UpgradeTierDef tier1 = GetTier(lineId, 1);
            return completedDay >= tier1.UnlockAfterCompletedDay;
        }

        /// <summary>
        /// Retorna a definição completa (custo, dia de desbloqueio, nome e efeito) de uma linha e nível (1 ou 2).
        /// </summary>
        public static UpgradeTierDef GetTier(UpgradeLineId lineId, int level)
        {
            int clampedLevel = level <= 1 ? 1 : 2;

            switch (lineId)
            {
                case UpgradeLineId.Expediente:
                    return clampedLevel == 1
                        ? new UpgradeTierDef(
                            UpgradeLineId.Expediente, 1, "EXPEDIENTE",
                            "Café da Repartição",
                            "+15s no expediente diário (135s -> 150s).",
                            30, 1)
                        : new UpgradeTierDef(
                            UpgradeLineId.Expediente, 2, "EXPEDIENTE",
                            "Relógio Descalibrado",
                            "Relógio corre 50% mais devagar com o Manual aberto.",
                            55, 1);

                case UpgradeLineId.DespachoCarimbos:
                    return clampedLevel == 1
                        ? new UpgradeTierDef(
                            UpgradeLineId.DespachoCarimbos, 1, "DESPACHO & CARIMBOS",
                            "Almofada de Secagem Rápida",
                            "+5 CR extras por acerto enquanto RITMO (x3+) estiver ativo.",
                            35, 1)
                        : new UpgradeTierDef(
                            UpgradeLineId.DespachoCarimbos, 2, "DESPACHO & CARIMBOS",
                            "Pistão Pneumático Lubrificado",
                            "Metade do tempo de retorno da alavanca e troca entre almas.",
                            60, 1);

                case UpgradeLineId.BalancaPesar:
                    return clampedLevel == 1
                        ? new UpgradeTierDef(
                            UpgradeLineId.BalancaPesar, 1, "BALANÇA DO PESAR",
                            "Pivô Calibrado",
                            "Balança estabiliza 2x mais rápido ao pousar relíquia.",
                            35, 2)
                        : new UpgradeTierDef(
                            UpgradeLineId.BalancaPesar, 2, "BALANÇA DO PESAR",
                            "Pratos Sensíveis",
                            "Destaque visual claro quando a relíquia contradiz o dossiê.",
                            65, 2);

                case UpgradeLineId.TintaReveladora:
                    return clampedLevel == 1
                        ? new UpgradeTierDef(
                            UpgradeLineId.TintaReveladora, 1, "TINTA REVELADORA",
                            "Frasco Ampliado",
                            "Aumenta cargas diárias de tinta de 3 para 5.",
                            40, 3)
                        : new UpgradeTierDef(
                            UpgradeLineId.TintaReveladora, 2, "TINTA REVELADORA",
                            "Fórmula Concentrada",
                            "Revelação instantânea de rasuras com realce luminoso.",
                            70, 3);

                case UpgradeLineId.CabineSanidade:
                default:
                    return clampedLevel == 1
                        ? new UpgradeTierDef(
                            UpgradeLineId.CabineSanidade, 1, "CABINE & SANIDADE",
                            "Luminária Estabilizada",
                            "Reduz em 30% o impacto de sanidade em depoimentos pesados.",
                            30, 2)
                        : new UpgradeTierDef(
                            UpgradeLineId.CabineSanidade, 2, "CABINE & SANIDADE",
                            "Amplificador de Interfone",
                            "Destaca hesitações ou mentiras nas respostas do Interfone.",
                            55, 4);
            }
        }
    }
}
