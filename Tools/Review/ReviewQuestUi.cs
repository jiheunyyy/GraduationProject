using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEngine;

public static class ReviewQuestUi
{
    public static async Task<object> Run()
    {
        using var scope = VerificationScope.Runtime(isolateRecords: false);
        var app = scope.App;
        var original = app.Quests;
        System.IO.Directory.CreateDirectory(VerificationScope.ReviewDirectory + "/Quests");
        app.BeginScanning();
        app.hud.PhonePreview = true;
        app.boardView.SetDebug(false);
        int checkedKinds = 0;
        try
        {
            for (int pair = 0; pair < 3; pair++)
            {
                app.Restart();
                var quests = new Quest[2];
                for (int i = 0; i < 2; i++)
                {
                    var kind = (QuestKind)(pair * 2 + i);
                    quests[i] = new Quest(
                        kind,
                        kind == QuestKind.AllAsPlanned ? new[] { "snow", "flower", "swamp" } : null,
                        app.settings.biomeDefinitions,
                        app.settings.questDatabase.quests.First(q => q.condition == kind)
                    );
                    var progress = QuestJudge.Evaluate(quests[i], new RoundEventLog("ui"), false);
                    if (Regex.IsMatch(quests[i].Name + quests[i].Description + progress.Detail, "[A-Za-z]"))
                        throw new Exception("English visible in " + kind);
                    checkedKinds++;
                }
                typeof(HuntSession).GetProperty("Quests").SetValue(app, new QuestSet(quests, 1));
                app.StartRound();
                app.Sensors.FreezeGame = true;
                await Task.Delay(200);
                await VerificationScope.Capture(VerificationScope.ReviewDirectory + "/Quests/quests-countdown-" + pair + ".png");
                app.Round.Tick(app.settings.confirmationSeconds + .01f);
                await Task.Delay(100);
                typeof(HuntHud)
                    .GetField("questsExpanded", BindingFlags.NonPublic | BindingFlags.Instance)
                    .SetValue(app.hud, true);
                await Task.Delay(200);
                await VerificationScope.Capture(VerificationScope.ReviewDirectory + "/Quests/quests-playing-" + pair + ".png");
            }
            return new { checkedKinds, captures = 6 };
        }
        finally
        {
            typeof(HuntSession).GetProperty("Quests").SetValue(app, original);
        }
    }
}
