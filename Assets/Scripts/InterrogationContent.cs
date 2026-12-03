using System.Collections.Generic;
using UnityEngine;

public static class InterrogationContent
{
    private static QuestionDef Q(Stimulus t, int i, string text, string human, string replicant)
    {
        return new QuestionDef(t, i, text, human, replicant);
    }

    public static Persona ForNpc(string npcObjectName)
    {
        string n = (npcObjectName ?? "").ToLowerInvariant();
        if (n.Contains("svetloliki")) return Medic();
        if (n.Contains("sereja")) return Courier();
        return (Mathf.Abs(n.GetHashCode()) % 2 == 0) ? Courier() : Medic();
    }

    public static QuestionDef FactQuestion(FactDef f)
    {
        return new QuestionDef(Stimulus.Neutral, 0, f.question, "", "") { factKey = f.key };
    }

    public static QuestionDef[] PickTurn(QuestionDef[] pool, HashSet<QuestionDef> asked, bool first)
    {
        var left = new List<QuestionDef>();
        foreach (QuestionDef q in pool) if (!asked.Contains(q)) left.Add(q);
        int show = Mathf.Min(3, left.Count);

        for (int attempt = 0; attempt < 60; attempt++)
        {
            var list = new List<QuestionDef>(left);
            var picked = new List<QuestionDef>();
            while (picked.Count < show)
            {
                int k = Random.Range(0, list.Count);
                picked.Add(list[k]);
                list.RemoveAt(k);
            }

            int neutral = 0, charged = 0;
            var types = new HashSet<Stimulus>();
            foreach (QuestionDef q in picked)
            {
                if (q.intensity == 0) neutral++; else charged++;
                types.Add(q.type);
            }

            bool ok = first
                ? neutral == show
                : (neutral <= 1 && charged >= 2 && types.Count >= Mathf.Min(show, 3));
            if (ok) return picked.ToArray();
        }

        var fallback = new QuestionDef[show];
        for (int i = 0; i < show; i++) fallback[i] = left[i];
        return fallback;
    }

    private static Persona Courier()
    {
        return new Persona
        {
            key = "courier",
            label = "COURIER",
            facts = new[]
            {
                new FactDef("age", "AGE", "ВОЗРАСТ", "How old are you?", "I'm {0}. Feels like more after a night shift.", "41", false, "38", "45", "47"),
                new FactDef("born", "BORN IN", "РОДИЛСЯ", "Which district were you born in?", "{0} district. Never lived anywhere else for long.", "East", false, "Harbor", "North", "Old Town"),
                new FactDef("years", "YEARS AT JOB", "СТАЖ", "How many years at Brandt Freight?", "{0} years. My back reminds me every morning.", "11", true, "7", "8", "14", "15"),
                new FactDef("floor", "FLOOR", "ЭТАЖ", "Which floor do you live on?", "Floor {0}. No elevator, so I know every stair.", "3", false, "2", "5", "6"),
                new FactDef("sib", "SIBLINGS", "БРАТЬЯ/СЁСТРЫ", "How many siblings do you have?", "{0}. We don't talk as much as we should.", "1", false, "0", "2", "3"),
                new FactDef("shift", "SHIFT ENDS", "КОНЕЦ СМЕНЫ", "When does your shift end?", "{0}. If nobody's late.", "06:00", false, "05:00", "07:00", "08:00")
            },
            pool = new[]
            {
                Q(Stimulus.Neutral, 0, "State your name and occupation for the record.",
                    "Sergei Volkov. Night courier, Brandt Freight. Eleven years now, and my back reminds me every morning.",
                    "Sergei Volkov. Courier, Brandt Freight. Length of employment: eleven years."),
                Q(Stimulus.Neutral, 0, "What did you have for breakfast today?",
                    "Coffee. Black, burnt, from the machine at the depot. And half a stale pastry, if that counts.",
                    "Coffee and a protein bar. A standard morning intake."),
                Q(Stimulus.Neutral, 0, "Describe the weather outside right now.",
                    "Wet. That thin rain that gets inside your collar. I walked here, so I know.",
                    "Overcast with light precipitation. About nine degrees."),
                Q(Stimulus.Neutral, 0, "How many hours did you sleep last night?",
                    "Maybe five? The neighbors fought, then the pipes started. Don't ask me about the pipes.",
                    "Six hours and twelve minutes."),
                Q(Stimulus.Empathy, 1, "A stranger drops their groceries and apples roll into the road. What do you do?",
                    "I help. Probably get splashed by a passing car doing it. Last winter I picked up oranges for a woman and she gave me one.",
                    "I help them collect the apples. It is the decent thing to do."),
                Q(Stimulus.Memory, 1, "Tell me about the first place you remember living.",
                    "A flat above a bakery. The whole stairwell smelled of bread. I used to sit on the landing and count the loaves going out.",
                    "A residential building in the east district. Third floor. It was adequate."),
                Q(Stimulus.Fear, 1, "You are alone in an elevator and the lights go out. What goes through your mind?",
                    "That I'm an idiot for not taking the stairs. Then I start counting seconds. I hate small dark boxes.",
                    "That I should stay calm and press the emergency button until power returns."),
                Q(Stimulus.Moral, 1, "You find a wallet stuffed with cash and nobody is around. What happens next?",
                    "I look around like a thief, which is stupid. Then I check the ID and walk it to the police desk. The money part... yeah, I think about it.",
                    "I return it to the owner. Keeping it would be theft."),
                Q(Stimulus.Fear, 2, "Something heavy slams against your door at three in the morning. You live alone. What do you do?",
                    "Heart in my throat. I grab a flashlight, the heaviest one, and I stay very, very quiet.",
                    "I check the peephole, assess the situation, and call security if needed."),
                Q(Stimulus.Empathy, 2, "A child is crying alone at a train station and the crowd keeps walking. Do you stop?",
                    "Yes. I get down on one knee, ask their name, and stay until someone shows up. I hate how fast people look away.",
                    "Yes. I would find a station employee so the child can be looked after."),
                Q(Stimulus.Moral, 2, "Your closest friend asks you to lie to the police for them. They say it is life or death. Do you?",
                    "God. I'd... probably do it. And hate myself afterwards. Don't make me say that twice.",
                    "No. Obstructing an investigation harms everyone involved, including them."),
                Q(Stimulus.Memory, 2, "Tell me about the worst day of your life.",
                    "The day my father stopped recognizing me. He looked at me like a stranger on a bus. I held his hand anyway.",
                    "A day when a shipment failed and I was reprimanded. It was stressful.")
            }
        };
    }
public static Persona ForIndex(int i)
{
    return i == 0 ? Courier() : Medic();
}
    private static Persona Medic()
    {
        return new Persona
        {
            key = "medic",
            label = "MEDIC",
            facts = new[]
            {
                new FactDef("age", "AGE", "ВОЗРАСТ", "How old are you?", "{0}. Nights add a decade, though.", "34", false, "31", "37", "40"),
                new FactDef("born", "BORN IN", "РОДИЛАСЬ", "Which district were you born in?", "{0}. I can still smell the docks when it rains.", "Harbor", false, "East", "North", "Old Town"),
                new FactDef("years", "YEARS AT JOB", "СТАЖ", "How many years at St. Aurelia?", "{0} years. Feels like both more and less.", "9", true, "5", "6", "12", "13"),
                new FactDef("floor", "FLOOR", "ЭТАЖ", "Which floor do you live on?", "Floor {0}. The elevator works one day in three.", "5", false, "2", "3", "8"),
                new FactDef("sib", "SIBLINGS", "БРАТЬЯ/СЁСТРЫ", "How many siblings do you have?", "{0}, counting the one I lost.", "2", false, "0", "1", "4"),
                new FactDef("shift", "SHIFT ENDS", "КОНЕЦ СМЕНЫ", "When does your shift end?", "{0}. In theory.", "07:00", false, "05:00", "06:00", "09:00")
            },
            pool = new[]
            {
                Q(Stimulus.Neutral, 0, "State your name and occupation for the record.",
                    "Noor Hale. Paramedic at St. Aurelia. Nights, mostly. Sleep is something other people do.",
                    "Noor Hale. Paramedic, St. Aurelia General. Years of service: nine."),
                Q(Stimulus.Neutral, 0, "What did you eat today?",
                    "Half a sandwich and a lot of vending machine tea. Don't tell my doctor, I know exactly what she'd say.",
                    "A sandwich and tea. Roughly nine hundred calories."),
                Q(Stimulus.Neutral, 0, "What color is the wall behind me?",
                    "Gray-green? Like old hospital paint. It gives me a headache, honestly.",
                    "Gray-green. Approximately RAL 7009."),
                Q(Stimulus.Neutral, 0, "How long does it take you to get here from your home?",
                    "Forty minutes if the tram behaves. Last night it didn't. Ask me about the tram.",
                    "Thirty-eight minutes."),
                Q(Stimulus.Empathy, 1, "A coworker is crying in the break room and you do not know why. What do you do?",
                    "Sit next to them, hand over tea, say nothing. People usually talk once you stop asking.",
                    "I ask whether they need assistance and offer to contact a supervisor."),
                Q(Stimulus.Memory, 1, "What smell takes you back to your childhood?",
                    "Cut grass and hot tar. Summer afternoons at my grandmother's, chasing the neighbor's goat. Don't laugh.",
                    "Fresh bread. It is associated with positive early experiences."),
                Q(Stimulus.Fear, 1, "You are driving at night and see someone standing in the middle of the road. What do you do?",
                    "Brake hard, flick the lights, heart pounding. My hands start trembling, which is embarrassing given my job.",
                    "I reduce speed, stop safely, and assess the person's condition."),
                Q(Stimulus.Moral, 1, "A patient begs you not to tell his family how sick he is. What do you do?",
                    "I hate this one. I'd tell him he has to tell them himself, and that I'll sit with him while he does.",
                    "I follow patient confidentiality policy and encourage him to inform them."),
                Q(Stimulus.Fear, 2, "You are trapped in a burning stairwell and the smoke is thick. What do you do?",
                    "Low and slow. Wet cloth over my face. My mind goes white for a second. I just keep telling myself to breathe.",
                    "I stay low, cover my airways, and move to the nearest exit."),
                Q(Stimulus.Empathy, 2, "A child asks if their mother is going to be okay. You do not know. What do you say?",
                    "I kneel down. I tell them I don't know yet, but that we're doing everything we can. And then I try not to cry.",
                    "I reassure the child and say that medical professionals are doing their best."),
                Q(Stimulus.Moral, 2, "You could end someone's suffering by breaking the law, quietly. Nobody would ever know. Do you?",
                    "That question is cruel. I... I've wanted to. I never did. I don't know if that makes me a good person.",
                    "No. Ending a life outside the legal framework is prohibited."),
                Q(Stimulus.Memory, 2, "Tell me about someone you lost.",
                    "My brother. Seven years ago. I still call his number sometimes just to hear the machine say his name.",
                    "A relative passed away several years ago. The grieving process has been completed.")
            }
        };
    }
}