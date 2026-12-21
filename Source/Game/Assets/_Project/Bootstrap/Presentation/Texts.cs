using System;
using System.Collections.Generic;
using System.Text;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Bootstrap.Presentation
{
    /// <summary>
    /// Textos exibidos e formatação pt-BR. Centralizado para a localização (pt-BR + en) entrar depois
    /// sem caçar strings pelo código. Formatação feita à mão: não depende dos dados de cultura do runtime.
    /// </summary>
    public static class Texts
    {
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["nfe.mvp"] = "MVP do emissor de NF-e",
            ["nfe.danfe"] = "DANFE em PDF",
            ["nfe.cancelamento"] = "Cancelamento de NF-e",
            ["nfe.cce"] = "Carta de Correção (CC-e)",
            ["nfe.inutilizacao"] = "Inutilização de numeração",
            ["nfe.envio_email"] = "Envio do XML por e-mail",
            ["nfe.importacao_xml"] = "Importação de XML",
            ["nfe.manifestacao"] = "Manifestação do destinatário",
            ["nfe.relatorios"] = "Relatórios fiscais",
            ["nfe.contingencia_epec"] = "Contingência EPEC",
            ["bug.producao"] = "Bug em produção",
            ["cliente.melhoria"] = "Melhoria pedida por cliente",
            ["suporte.chamado"] = "Chamado de suporte",
            ["nt.novo_campo_obrigatorio"] = "Novo campo obrigatório no XML",
            ["nt.nova_regra_validacao"] = "Nova regra de validação",
            ["nt.alteracao_leiaute"] = "Alteração de leiaute",
            ["nt.novo_codigo_beneficio_fiscal"] = "Novo código de benefício fiscal",
            ["nt.grupo_ibs_cbs"] = "Grupo IBS/CBS (Reforma Tributária)",
            ["office.garagem"] = "Garagem",
            ["office.sala"] = "Sala comercial",
            ["office.escritorio"] = "Escritório",
            ["office.andar"] = "Andar corporativo",
            ["office.predio"] = "Prédio próprio",
            ["linha.nfce"] = "NFC-e (varejo)",
            ["linha.nfse"] = "NFS-e Nacional (serviços)",
            ["linha.cte"] = "CT-e (transporte)",
            ["linha.mdfe"] = "MDF-e (manifesto de carga)",
            ["linha.efd"] = "SPED / EFD ICMS-IPI",
            ["linha.ibscbs"] = "Apuração IBS/CBS",
            ["seg.varejo"] = "Varejo",
            ["seg.servicos"] = "Serviços",
            ["seg.industria"] = "Indústria",
            ["seg.transporte"] = "Transporte",
            ["seg.contabil"] = "Escritórios contábeis",
            ["plano.basico"] = "Básico",
            ["plano.pro"] = "Pro",
            ["plano.empresarial"] = "Empresarial",
            ["canal.organico"] = "Orgânico (reputação)",
            ["canal.indicacao"] = "Indicação de clientes",
            ["canal.anuncios"] = "Anúncios digitais",
            ["canal.contadores"] = "Parceria com contadores",
            ["canal.feiras"] = "Feiras do setor",
            ["canal.erp"] = "Integração com ERPs",
            ["canal.produto"] = "Linhas de produto",
            ["canal.fundador"] = "Fundador em vendas",
            ["canal.vendas"] = "Equipe de vendas",
            ["rodada.anjo"] = "Investidor anjo",
            ["rodada.seed"] = "Rodada seed",
            ["fase.garagem"] = "Garagem",
            ["fase.sala"] = "Sala comercial",
            ["fase.escritorio"] = "Escritório",
            ["fase.andar"] = "Andar corporativo",
            ["fase.predio"] = "Prédio próprio",
            ["meta.lancar"] = "Lançar o emissor de NF-e",
            ["meta.clientes_10"] = "Chegar a 10 clientes",
            ["meta.nt_1"] = "Entregar 1 nota técnica no prazo",
            ["meta.clientes_50"] = "Chegar a 50 clientes",
            ["meta.satisfacao_70"] = "Satisfação média de 70",
            ["meta.linhas_1"] = "Lançar 1 linha de produto",
            ["meta.projetos_1"] = "Concluir 1 projeto de operação",
            ["meta.clientes_250"] = "Chegar a 250 clientes",
            ["meta.receita_100k"] = "Receita de R$ 100 mil por mês",
            ["meta.moral_70"] = "Moral média da equipe de 70",
            ["meta.linhas_4"] = "Lançar 4 linhas de produto",
            ["meta.clientes_1000"] = "Chegar a 1.000 clientes",
            ["meta.receita_400k"] = "Receita de R$ 400 mil por mês",
            ["meta.linhas_6"] = "Lançar 6 linhas de produto",
            ["meta.nt_10"] = "Entregar 10 notas técnicas no prazo",
            ["meta.clientes_3000"] = "Chegar a 3.000 clientes",
            ["meta.receita_1m"] = "Receita de R$ 1 milhão por mês",
            ["meta.satisfacao_85"] = "Satisfação média de 85",
            ["benef.home_office"] = "Home office",
            ["benef.vale_refeicao"] = "Vale-refeição",
            ["benef.plano_saude"] = "Plano de saúde",
            ["feira.varejo"] = "Feira do Varejo",
            ["feira.logistica"] = "Feira de Logística",
            ["feira.industria"] = "Feira da Indústria",
            ["ops.integracao_erp"] = "Integração com ERPs parceiros",
            ["ops.base_conhecimento"] = "Base de conhecimento",
            ["ops.testes_automatizados"] = "Testes automatizados",
            ["ops.acompanhamento_fiscal"] = "Acompanhamento fiscal",
            ["ops.monitoramento"] = "Monitoramento",
            ["ops.portal_cliente"] = "Portal do cliente",
            ["ops.ci_cd"] = "Entrega contínua (CI/CD)",
            ["infra.vps"] = "Servidor VPS",
            ["infra.nuvem"] = "Nuvem gerenciada",
            ["infra.cluster"] = "Cluster com alta disponibilidade",
            ["infra.multiregiao"] = "Multirregião",
            ["infra.incidente"] = "Incidente de infraestrutura",
            ["nfe.emissao_autorizacao"] = "Emissão e autorização de NF-e",
            ["nfe.danfe_pdf"] = "DANFE em PDF",
            ["nfe.carta_correcao"] = "Carta de Correção (CC-e)",
            ["nfe.inutilizacao_numeracao"] = "Inutilização de numeração",
            ["nfe.envio_xml_email"] = "Envio do XML por e-mail",
            ["nfe.manifestacao_destinatario"] = "Manifestação do destinatário",
            ["nfe.relatorios_fiscais"] = "Relatórios fiscais",
        };

        private static readonly string[] WeekDays = { "dom", "seg", "ter", "qua", "qui", "sex", "sáb" };
        private static readonly string[] Months = { "jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez" };

        public static string Name(string id) =>
            string.IsNullOrEmpty(id) ? string.Empty : Names.TryGetValue(id, out var n) ? n : id;

        /// <summary>Nome do nível de escritório; aceita o id com ou sem o prefixo "office.".</summary>
        public static string Office(string id) =>
            Name(id != null && id.StartsWith("office.", StringComparison.Ordinal) ? id : "office." + id);

        public static string Kind(TaskKind kind)
        {
            switch (kind)
            {
                case TaskKind.Bug: return "Bug";
                case TaskKind.Regulatory: return "Fiscal";
                case TaskKind.Support: return "Suporte";
                default: return "Feature";
            }
        }

        public static string Role(EmployeeRole role)
        {
            switch (role)
            {
                case EmployeeRole.Support: return "Suporte";
                case EmployeeRole.Sales: return "Vendas";
                case EmployeeRole.DevOps: return "DevOps";
                default: return "Dev";
            }
        }

        public static string RoleHelp(EmployeeRole role)
        {
            switch (role)
            {
                case EmployeeRole.Support: return "atende chamados bem mais rápido e, sem chamados, ajuda em bugs; não pega features nem Notas Técnicas sozinho";
                case EmployeeRole.Sales: return "não pega tarefas: traz clientes, com retorno em Investir → Comercial";
                case EmployeeRole.DevOps: return "resolve incidentes e projetos internos mais rápido e faz a infraestrutura aguentar mais clientes";
                default: return "pega qualquer tarefa, pela prioridade do Backlog";
            }
        }

        public static string Focus(FounderFocus focus)
        {
            switch (focus)
            {
                case FounderFocus.Support: return "Suporte";
                case FounderFocus.Sales: return "Vendas";
                default: return "Desenvolvimento";
            }
        }

        public static string FocusHelp(FounderFocus focus)
        {
            switch (focus)
            {
                case FounderFocus.Support: return "atende chamados primeiro, 50% mais rápido";
                case FounderFocus.Sales: return "não programa, mas traz mais clientes por dia";
                default: return "pega a tarefa de maior prioridade do Backlog";
            }
        }

        /// <summary>R$ 1.234,56 (negativos: -R$ 1.234,56).</summary>
        public static string Money(long cents, bool showCents = true)
        {
            long abs = Math.Abs(cents);
            long reais = abs / 100;
            var sb = new StringBuilder();
            if (cents < 0) sb.Append('-');
            sb.Append("R$ ").Append(GroupThousands(reais));
            if (showCents) sb.Append(',').Append((abs % 100).ToString("00"));
            return sb.ToString();
        }

        public static string Money(Money m, bool showCents = true) => Money(m.Cents, showCents);

        /// <summary>Número com vírgula decimal, qualquer que seja a cultura do Windows. Ex.: Decimal(2.5, "0.0") = "2,5".</summary>
        public static string Decimal(double value, string format) =>
            value.ToString(format, System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

        public static string GroupThousands(long value)
        {
            string digits = Math.Abs(value).ToString();
            var sb = new StringBuilder();
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0) sb.Append('.');
                sb.Append(digits[i]);
            }
            return (value < 0 ? "-" : string.Empty) + sb;
        }

        /// <summary>"seg 04/01/2027 09:30".</summary>
        public static string DateTime(GameTime t)
        {
            var d = t.ToDateTime();
            return $"{WeekDays[(int)d.DayOfWeek]} {d.Day:00}/{d.Month:00}/{d.Year} {d.Hour:00}:{d.Minute:00}";
        }

        public static string Date(GameTime t)
        {
            var d = t.ToDateTime();
            return $"{d.Day:00}/{d.Month:00}/{d.Year}";
        }

        public static string MonthYear(int year, int month) => $"{Months[Math.Max(1, Math.Min(12, month)) - 1]}/{year}";

        public static string Days(long minutes)
        {
            long days = minutes / GameTime.MinutesPerDay;
            return days == 1 ? "1 dia" : $"{days} dias";
        }

        public static string Percent(double fraction) => $"{Math.Round(fraction * 100):0}%";
    }
}
