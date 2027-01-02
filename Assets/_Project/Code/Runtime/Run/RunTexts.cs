using System;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// Every player-facing text of a run (briefing, readouts, station labels, AI messages, the tablet, end screen), read from
    /// <c>Data/Run/run_texts.json</c>. The field names are the JSON keys. A text may contain <c>{name}</c> placeholders;
    /// <see cref="Fill"/> replaces them.
    /// </summary>
    [Serializable]
    public sealed class RunTexts
    {
        public string briefingTitle;
        public string[] briefingParagraphs;
        public string briefingButton;
        public string runStartedHint;

        public string rackInspectPrompt;
        public string rackConnectPrompt;
        public string rackCutNetworkPrompt;
        public string rackCutPowerPrompt;
        public string rackNetworkCutMessage;
        public string readoutTemplate;
        public string fansRunning;
        public string fansStopped;
        public string fansLoud;
        public string loadMixed;
        public string loadNetworkOnly;
        public string loadLow;
        public string loadFull;
        public string[] wrongDisconnectMessages;
        public string stationLockedPrompt;
        public string uploadTitle;
        public string uploadBuffer;
        public string uploadKill;
        public string uploadThrottle;
        public string uploadPickTop;
        public string uploadPickRow;
        public string uploadPickColumn;
        public string uploadKillIn;
        public string uploadNow;
        public string uploadThrottled;
        public string breachLockedMessage;

        public string traceTitle;
        public string traceReference;
        public string traceHopEdge;
        public string traceHopCore;
        public string traceHopRow;
        public string traceStrikes;
        public string traceFollow;
        public string traceLost;
        public string traceEdgeName;
        public string traceCoreName;
        public string traceRowName;
        public string traceCustomerName;
        public string traceDoneLabel;
        public string traceLockedMessage;
        public string hallRowClue;
        public string powerClue;
        public string aisleClue;
        public string returnBoardPrompt;
        public string returnBoardReadPrompt;
        public string coolingPanelTitle;
        public string coolingPanelStatus;

        public string thermometerRack;
        public string thermometerOtherRack;
        public string thermometerRoom;

        public string toolThermometer;
        public string toolClampMeter;
        public string toolPickupPrompt;
        public string toolThermometerHint;
        public string toolClampHint;
        public string toolBenchLabel;

        public string throttleReady;
        public string throttleActive;
        public string throttleCooldown;


        public string breakerName;
        public string breakerOpenPrompt;
        public string breakerClosePrompt;
        public string cablePrompt;
        public string cableNeedsClamp;
        public string cableTakeClamp;
        public string cableTooFar;
        public string cableReading;
        public string clampDisplayUnit;
        public string diagramTitle;
        public string diagramBusbar;
        public string diagramDestination;
        public string diagramLegend;
        public string diagramPrompt;
        public string diagramSaved;
        public string casePhoto;
        public string casePhotoHint;
        public string meterPanelTitle;

        public string consolePrompt;
        public string uplinkTitle;
        public string uplinkCopy;
        public string uplinkGraphLabel;
        public string uplinkDrops;
        public string patchDoorOpenPrompt;
        public string patchDoorClosePrompt;
        public string jumperPrompt;
        public string jumperOutPrompt;
        public string jumperThrottled;
        public string jumperDropped;
        public string uploadThrottleBusy;

        public string dogCaption;
        public string calendarNote;
        public string securityTitle;
        public string securityUser;
        public string securityPassword;
        public string securityHint;
        public string securityLogIn;
        public string securityCrack;
        public string securityWrong;
        public string accountTitle;
        public string accountDoorLog;
        public string accountMessages;
        public string accountAccess;
        public string accountPick;
        public string doorLogHeader;
        public string doorLogLine;
        public string messagesHeader;
        public string accessNone;
        public string accessGrant;
        public string accessDone;
        public string aisleLockedPrompt;
        public string aisleSealedPrompt;
        public string logSealed;
        public string logMessage;
        public string messageRowClue;
        public string exclusionClue;
        public string[] dogNames;
        public string[] technicianMessages;

        public string tabletCaseTitle;
        public string tabletStatusTitle;
        public string tabletChatTitle;
        public string chatOnline;
        public string chatHint;
        public string tabletLinkTitle;
        public string chatEmpty;
        public string chatUnread;
        public string chatYou;
        public string chatTyping;
        public string chatSend;
        public string chatSent;
        public string chatRow;
        public string chatFeeder;
        public string chatReturnLine;
        public string chatRackTemperature;
        public string chatRackInspection;
        public string chatRackBoth;
        public string chatPulled;
        public string logPulled;
        public string linkIdle;
        public string linkConnected;
        public string linkLive;
        public string linkAccess;
        public string caseMapTitle;
        public string caseLogTitle;
        public string caseLegend;
        public string aisleNorth;
        public string aisleSouth;
        public string markSuspect;
        public string markRuledOut;
        public string logEmpty;
        public string logTrace;
        public string logFeeder;
        public string logReturnLine;
        public string logRack;
        public string logRackTemperature;
        public string logRackInspection;
        public string statusExfiltration;
        public string statusThrottle;
        public string statusWrong;

        public string endWonTitle;
        public string endLostTitle;
        public string endTime;
        public string endExfiltration;
        public string endWrongDisconnects;
        public string endSeed;
        public string endPlayAgain;
        public string endMainMenu;

        /// <summary>Reads the texts; returns null (and logs why) if the file is missing or not valid.</summary>
        public static RunTexts Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                Debug.LogError("RunTexts: the texts file is empty or missing.");
                return null;
            }
            try
            {
                return JsonUtility.FromJson<RunTexts>(json);
            }
            catch (Exception exception)
            {
                Debug.LogError("RunTexts: the texts file is not valid JSON: " + exception.Message);
                return null;
            }
        }

        /// <summary>Replaces <c>{key}</c> in <paramref name="template"/> by the value after it: <c>Fill(t, "rack", "A1-N02")</c>.</summary>
        public static string Fill(string template, params string[] keyValues)
        {
            if (string.IsNullOrEmpty(template)) return string.Empty;

            string text = template;
            for (int i = 0; i + 1 < keyValues.Length; i += 2)
            {
                text = text.Replace("{" + keyValues[i] + "}", keyValues[i + 1]);
            }
            return text;
        }

        public string ToolName(ColdShutdown.Core.ToolKind tool) => tool == ColdShutdown.Core.ToolKind.ClampMeter ? toolClampMeter : toolThermometer;

        public string FansText(ColdShutdown.Core.RackFans fans) =>
            fans == ColdShutdown.Core.RackFans.Stopped ? fansStopped : fans == ColdShutdown.Core.RackFans.Loud ? fansLoud : fansRunning;

        public string LoadText(ColdShutdown.Core.RackLoad load) =>
            load == ColdShutdown.Core.RackLoad.NetworkOnly ? loadNetworkOnly
            : load == ColdShutdown.Core.RackLoad.Low ? loadLow
            : load == ColdShutdown.Core.RackLoad.FullAccelerators ? loadFull
            : loadMixed;
    }
}
