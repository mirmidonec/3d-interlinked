using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Весь текстовый контент допроса. Только английский.
/// Структура: 5 раундов. Раунд 1: три нейтральных вопроса (базовая линия).
/// Раунды 2-5: пул из 4 вопросов, игроку показывают 3 разных.
/// У каждого вопроса два ответа: человеческий (конкретный, живой, неидеальный)
/// и репликанта (гладкий, "правильный", без деталей или слишком точный).
/// Личность (человек/репликант) выбирается на каждый день отдельно и от персонажа не зависит.
/// </summary>
public static class InterrogationContent
{
    private static QuestionDef Q(Stimulus t, int i, string text, string human, string replicant)
    {
        return new QuestionDef(t, i, text, human, replicant);
    }

    /// <summary>Персонаж берётся по имени объекта NPC в сцене.</summary>
    public static Persona ForNpc(string npcObjectName)
    {
        string n = (npcObjectName ?? "").ToLowerInvariant();
        if (n.Contains("svetloliki")) return Medic();
        if (n.Contains("sereja")) return Courier();
        return (Mathf.Abs(n.GetHashCode()) % 2 == 0) ? Courier() : Medic();
    }

    /// <summary>Выбирает из пула раунда нужное число вопросов: разные типы, не больше одного нейтрального.</summary>
    public static QuestionDef[] PickRound(RoundDef round, bool firstRound)
    {
        int show = Mathf.Min(round.show, round.pool.Length);
        if (show >= round.pool.Length) return (QuestionDef[])round.pool.Clone();

        for (int attempt = 0; attempt < 40; attempt++)
        {
            var list = new List<QuestionDef>(round.pool);
            var picked = new List<QuestionDef>();
            while (picked.Count < show && list.Count > 0)
            {
                int k = Random.Range(0, list.Count);
                picked.Add(list[k]);
                list.RemoveAt(k);
            }

            int neutral = 0;
            var types = new HashSet<Stimulus>();
            foreach (QuestionDef q in picked)
            {
                if (q.intensity == 0) neutral++;
                types.Add(q.type);
            }

            bool ok = firstRound || (neutral <= 1 && types.Count >= Mathf.Min(show, 3));
            if (ok) return picked.ToArray();
        }

        var fallback = new QuestionDef[show];
        for (int i = 0; i < show; i++) fallback[i] = round.pool[i];
        return fallback;
    }

    // ==================================================================
    // Персонаж A: ночной курьер. Немногословный, практичный.
    // ==================================================================
    private static Persona Courier()
    {
        var p = new Persona { key = "courier", label = "COURIER" };
        p.rounds = new[]
        {
            // 1. Базовая линия: нейтральные вопросы (показываем все три)
            new RoundDef(3,
                Q(Stimulus.Neutral, 0, "State your name and occupation for the record.",
                    "Sergei Volkov. Night courier, Brandt Freight. Eleven years now, and my back reminds me every morning.",
                    "Sergei Volkov. Courier, Brandt Freight. Length of employment: eleven years."),
                Q(Stimulus.Neutral, 0, "What did you have for breakfast today?",
                    "Coffee. Black, burnt, from the machine at the depot. And half a stale pastry, if that counts.",
                    "Coffee and a protein bar. A standard morning intake."),
                Q(Stimulus.Neutral, 0, "Describe the weather outside right now.",
                    "Wet. That thin rain that gets inside your collar. I walked here, so I know.",
                    "Overcast with light precipitation. About nine degrees.")),

            // 2.
            new RoundDef(3,
                Q(Stimulus.Empathy, 1, "A stranger drops their groceries and apples roll into the road. What do you do?",
                    "I help. Probably get splashed by a passing car doing it. Last winter I picked up oranges for a woman and she gave me one.",
                    "I help them collect the apples. It is the decent thing to do."),
                Q(Stimulus.Memory, 1, "Tell me about the first place you remember living.",
                    "A flat above a bakery. The whole stairwell smelled of bread. I used to sit on the landing and count the loaves going out.",
                    "A residential building in the east district. Third floor. It was adequate."),
                Q(Stimulus.Neutral, 0, "How many hours did you sleep last night?",
                    "Maybe five? The neighbors fought, then the pipes started. Don't ask me about the pipes.",
                    "Six hours and twelve minutes."),
                Q(Stimulus.Fear, 1, "You are alone in an elevator and the lights go out. What goes through your mind?",
                    "That I'm an idiot for not taking the stairs. Then I start counting seconds. I hate small dark boxes.",
                    "That I should stay calm and press the emergency button until power returns.")),

            // 3.
            new RoundDef(3,
                Q(Stimulus.Moral, 1, "You find a wallet stuffed with cash and nobody is around. What happens next?",
                    "I look around like a thief, which is stupid. Then I check the ID and walk it to the police desk. The money part... yeah, I think about it.",
                    "I return it to the owner. Keeping it would be theft."),
                Q(Stimulus.Fear, 2, "Something heavy slams against your door at three in the morning. You live alone. What do you do?",
                    "Heart in my throat. I grab a flashlight, the heaviest one, and I stay very, very quiet.",
                    "I check the peephole, assess the situation, and call security if needed."),
                Q(Stimulus.Empathy, 2, "A child is crying alone at a train station and the crowd keeps walking. Do you stop?",
                    "Yes. I get down on one knee, ask their name, and stay until someone shows up. I hate how fast people look away.",
                    "Yes. I would find a station employee so the child can be looked after."),
                Q(Stimulus.Memory, 1, "What is the last gift someone gave you that really mattered?",
                    "A scarf from my sister. Ugly green thing. I still wear it, mostly because she'd notice if I didn't.",
                    "A wristwatch. It keeps accurate time.")),

            // 4.
            new RoundDef(3,
                Q(Stimulus.Moral, 2, "Your closest friend asks you to lie to the police for them. They say it is life or death. Do you?",
                    "God. I'd... probably do it. And hate myself afterwards. Don't make me say that twice.",
                    "No. Obstructing an investigation harms everyone involved, including them."),
                Q(Stimulus.Fear, 2, "You wake up in a room you do not recognize and cannot remember how you got there. First thought?",
                    "My stomach drops. I check my pockets, my phone, my hands. Looking for anything familiar.",
                    "I would examine my surroundings and try to retrace my last known actions."),
                Q(Stimulus.Empathy, 2, "A dog is hit by a car in front of you and the driver speeds off. What do you do?",
                    "I run into the road without thinking. Jacket off, wrap the dog, shout for a vet. My hands shake for an hour after.",
                    "I call animal emergency services and stay with the animal until help arrives."),
                Q(Stimulus.Neutral, 0, "What is nine times seven?",
                    "Sixty-three. Is that a trick? It feels like a trick.",
                    "Sixty-three.")),

            // 5. Сильные триггеры
            new RoundDef(3,
                Q(Stimulus.Memory, 2, "Tell me about the worst day of your life.",
                    "The day my father stopped recognizing me. He looked at me like a stranger on a bus. I held his hand anyway.",
                    "A day when a shipment failed and I was reprimanded. It was stressful."),
                Q(Stimulus.Moral, 2, "You can save only one: a stranger with five children, or your best friend. You have ten seconds.",
                    "I... don't want to answer. My friend. I'd pick my friend, and I'd carry that forever.",
                    "The stranger. Five dependents outweigh one friend in total harm avoided."),
                Q(Stimulus.Fear, 2, "Someone you love tells you they no longer recognize you and asks you to leave. What do you feel?",
                    "Like the floor opened up. I'd keep saying my name, stupidly, over and over.",
                    "Concern. I would seek medical help for them immediately."),
                Q(Stimulus.Empathy, 2, "You are told someone you trusted died because of a mistake you made. What do you do?",
                    "I sit down. I can't speak. Then I start making a list of everything I could have done differently.",
                    "I review the incident and take responsibility according to procedure."))
        };
        return p;
    }

    // ==================================================================
    // Персонаж B: парамедик ночной смены. Тёплый, разговорчивый.
    // ==================================================================
    private static Persona Medic()
    {
        var p = new Persona { key = "medic", label = "MEDIC" };
        p.rounds = new[]
        {
            // 1. Базовая линия
            new RoundDef(3,
                Q(Stimulus.Neutral, 0, "State your name and occupation for the record.",
                    "Noor Hale. Paramedic at St. Aurelia. Nights, mostly. Sleep is something other people do.",
                    "Noor Hale. Paramedic, St. Aurelia General. Years of service: nine."),
                Q(Stimulus.Neutral, 0, "What did you eat today?",
                    "Half a sandwich and a lot of vending machine tea. Don't tell my doctor, I know exactly what she'd say.",
                    "A sandwich and tea. Roughly nine hundred calories."),
                Q(Stimulus.Neutral, 0, "What color is the wall behind me?",
                    "Gray-green? Like old hospital paint. It gives me a headache, honestly.",
                    "Gray-green. Approximately RAL 7009.")),

            // 2.
            new RoundDef(3,
                Q(Stimulus.Empathy, 1, "A coworker is crying in the break room and you do not know why. What do you do?",
                    "Sit next to them, hand over tea, say nothing. People usually talk once you stop asking.",
                    "I ask whether they need assistance and offer to contact a supervisor."),
                Q(Stimulus.Memory, 1, "What smell takes you back to your childhood?",
                    "Cut grass and hot tar. Summer afternoons at my grandmother's, chasing the neighbor's goat. Don't laugh.",
                    "Fresh bread. It is associated with positive early experiences."),
                Q(Stimulus.Neutral, 0, "How long does it take you to get here from your home?",
                    "Forty minutes if the tram behaves. Last night it didn't. Ask me about the tram.",
                    "Thirty-eight minutes."),
                Q(Stimulus.Fear, 1, "You are driving at night and see someone standing in the middle of the road. What do you do?",
                    "Brake hard, flick the lights, heart pounding. My hands start trembling, which is embarrassing given my job.",
                    "I reduce speed, stop safely, and assess the person's condition.")),

            // 3.
            new RoundDef(3,
                Q(Stimulus.Moral, 1, "A patient begs you not to tell his family how sick he is. What do you do?",
                    "I hate this one. I'd tell him he has to tell them himself, and that I'll sit with him while he does. Rules are rules, but people aren't rules.",
                    "I follow patient confidentiality policy and encourage him to inform them."),
                Q(Stimulus.Fear, 2, "You are trapped in a burning stairwell and the smoke is thick. What do you do?",
                    "Low and slow. Wet cloth over my face. My mind goes white for a second. I just keep telling myself to breathe.",
                    "I stay low, cover my airways, and move to the nearest exit."),
                Q(Stimulus.Empathy, 2, "A child asks if their mother is going to be okay. You do not know. What do you say?",
                    "I kneel down. I tell them I don't know yet, but that we're doing everything we can. And then I try not to cry.",
                    "I reassure the child and say that medical professionals are doing their best."),
                Q(Stimulus.Memory, 1, "Who taught you to be kind?",
                    "My dad, by accident. He fed every stray in the street and then pretended he hadn't.",
                    "My parents, and social norms.")),

            // 4.
            new RoundDef(3,
                Q(Stimulus.Moral, 2, "You could end someone's suffering by breaking the law, quietly. Nobody would ever know. Do you?",
                    "That question is cruel. I... I've wanted to. I never did. I don't know if that makes me a good person.",
                    "No. Ending a life outside the legal framework is prohibited."),
                Q(Stimulus.Fear, 2, "Someone follows you through an empty parking garage. The footsteps match yours. What do you do?",
                    "I speed up and fumble my keys, obviously. I'm already calling someone before I've decided to.",
                    "I move toward a lit area and contact emergency services."),
                Q(Stimulus.Empathy, 2, "Your oldest friend says they hate you and never want to see you again. What do you feel?",
                    "Like I swallowed a stone. I'd replay every conversation we ever had, looking for the crack.",
                    "Disappointment. I would try to understand their reasoning."),
                Q(Stimulus.Neutral, 0, "Say the alphabet backwards, starting from E.",
                    "E, D, C, B, A... that's it, right? You said from E, not from Z.",
                    "E, D, C, B, A.")),

            // 5. Сильные триггеры
            new RoundDef(3,
                Q(Stimulus.Memory, 2, "Tell me about someone you lost.",
                    "My brother. Seven years ago. I still call his number sometimes just to hear the machine say his name.",
                    "A relative passed away several years ago. The grieving process has been completed."),
                Q(Stimulus.Moral, 2, "If you could erase one painful memory forever, would you?",
                    "No. I want to say yes, but those memories made me, painful or not. Ask me again in ten years.",
                    "Yes. Removing distressing memories would improve psychological functioning."),
                Q(Stimulus.Fear, 2, "What is the one thing you are terrified of and have never told anyone?",
                    "Becoming numb. Doing this job so long that I stop feeling anything at all.",
                    "I do not experience persistent fear responses."),
                Q(Stimulus.Empathy, 2, "A dying stranger asks you to hold their hand. You have eleven minutes left on your shift. Do you stay?",
                    "I stay. I always stay. The paperwork can wait, I'll take the lecture.",
                    "I stay. Providing comfort is part of the protocol."))
        };
        return p;
    }
}
