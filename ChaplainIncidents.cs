namespace BellumCivile
{
    internal static partial class CouncilIncidentRegistry
    {
        private static void RegisterChaplainIncidents()
        {
            // The original "petition" suffixes are also used by saved cooldowns and pending incidents.
            Register(CreateAdvisorIncident(Chaplaincy.Seat, Chaplaincy.Spread, new AdvisorIncidentTemplate
            {
                EventSuffix = "petition",
                AspectId = CouncilIncidentAspects.ChaplainSpread,
                EffectLabel = "{=BC_ChaplainSpreadEffect}religious influence in the realm's settlements",
                Title = "{=BC_ChaplainRoad}Preachers on the Road",
                Description = "{=BC_ChaplainRoadBody}{NAME}, your chaplain, asks that travelling preachers be received as guests in every village of the realm. The headmen protest that many a poor household can scarcely feed its own, let alone provide for strangers who come knocking at their doors.",
                Endorse = "{=BC_ChaplainRoadYes}They shall have a place at every hearth.",
                Oppose = "{=BC_ChaplainRoadNo}The preachers must make their own provision.",
                Abstain = "{=BC_ChaplainRoadTrial}Let the wealthier villages receive them first.",
                EndorseSuccessResult = "{=BC_ChaplainRoadSuccess}The headmen divide the duty among the households. Soon even the most distant hamlets have heard the teachings of your faith.",
                EndorseNeutralResult = "{=BC_ChaplainRoadNeutral}The preachers find a welcome in most villages, though a few headmen take care to send them on their way before supper.",
                EndorseFailureResult = "{=BC_ChaplainRoadFailure}The headmen quarter the preachers upon those least able to refuse them. In many a village the very sight of a preacher now brings a shutter down.",
                OpposeResult = "{=BC_ChaplainRoadDeclined}Word goes out that no household is bound to receive a preacher. Several turn back for want of provisions.",
                AbstainSuccessResult = "{=BC_ChaplainRoadTrialSuccess}The wealthier villages make such good provision for the preachers that they can visit the poorer hamlets by day and return by nightfall.",
                AbstainNeutralResult = "{=BC_ChaplainRoadTrialNeutral}The preachers seldom stray beyond the villages where they are assured of a good meal.",
                AbstainFailureResult = "{=BC_ChaplainRoadTrialFailure}Every headman now pleads poverty. The preachers spend more time disputing the worth of a village than speaking to its people.",
                SuccessReason = "hospitality for travelling preachers",
                FailureReason = "resentment over the quartering of preachers",
                LimitedSuccessReason = "generous hosts in the wealthier villages",
                LimitedFailureReason = "a dispute over the cost of hospitality"
            }));

            Register(CreateAdvisorIncident(Chaplaincy.Seat, Chaplaincy.Spread, new AdvisorIncidentTemplate
            {
                EventSuffix = "local_tongue",
                AspectId = CouncilIncidentAspects.ChaplainSpread,
                EffectLabel = "{=BC_ChaplainSpreadEffect}religious influence in the realm's settlements",
                Title = "{=BC_ChaplainTongue}In the People's Tongue",
                Description = "{=BC_ChaplainTongueBody}{NAME}, your chaplain, reports that many among the common folk understand little of the teachings recited before them. Some of the younger preachers have taken to speaking in the local tongue, drawing great crowds wherever they go. Their elders fear that much of the meaning of the old teachings may be lost in the telling.",
                Endorse = "{=BC_ChaplainTongueYes}What good are wise words to those who cannot understand them?",
                Oppose = "{=BC_ChaplainTongueNo}The old teachings must be preserved as they were handed down to us.",
                Abstain = "{=BC_ChaplainTongueTrial}Let the preachers explain their meaning after the customary rites.",
                EndorseSuccessResult = "{=BC_ChaplainTongueSuccess}The preachers soon find themselves addressing crowds far greater than before. Even those who seldom attended the customary rites now linger afterwards to hear the teachings explained.",
                EndorseNeutralResult = "{=BC_ChaplainTongueNeutral}The common folk welcome the change, though several elders continue to insist upon the old manner of teaching.",
                EndorseFailureResult = "{=BC_ChaplainTongueFailure}Before long, neighbouring villages are quarrelling over whose preacher has understood the teachings correctly. The elders are quick to remind the court that they had warned of precisely this.",
                OpposeResult = "{=BC_ChaplainTongueDeclined}The preachers are instructed to preserve the ancient forms. Your chaplain receives the decision with some disappointment.",
                AbstainSuccessResult = "{=BC_ChaplainTongueTrialSuccess}The elders are satisfied that the customary rites remain undisturbed, while the faithful gather eagerly afterwards to hear their meaning explained.",
                AbstainNeutralResult = "{=BC_ChaplainTongueTrialNeutral}A handful remain to hear the explanations, though most depart as soon as the customary rites have ended.",
                AbstainFailureResult = "{=BC_ChaplainTongueTrialFailure}Several preachers offer explanations so contradictory that the faithful depart more bewildered than when they arrived.",
                SuccessReason = "preaching in the local tongue",
                FailureReason = "a quarrel over the old teachings",
                LimitedSuccessReason = "a welcome explanation of the rites",
                LimitedFailureReason = "contradictory accounts of the rites"
            }));

            Register(CreateAdvisorIncident(Chaplaincy.Seat, Chaplaincy.Spread, new AdvisorIncidentTemplate
            {
                EventSuffix = "place_of_worship",
                AspectId = CouncilIncidentAspects.ChaplainSpread,
                EffectLabel = "{=BC_ChaplainSpreadEffect}religious influence in the realm's settlements",
                Title = "{=BC_ChaplainWorship}A Place of Worship",
                Description = "{=BC_ChaplainWorshipBody}A delegation of villagers has come before {NAME}, your chaplain, asking leave to raise a place of worship upon common land. The chaplain believes that others will soon follow their example, though several village elders complain that the land is needed for grazing and has served their families for generations.",
                Endorse = "{=BC_ChaplainWorshipYes}Let such places be raised wherever the faithful require them.",
                Oppose = "{=BC_ChaplainWorshipNo}The villagers have greater need of their pastures.",
                Abstain = "{=BC_ChaplainWorshipTrial}Grant them leave to build upon unused ground.",
                EndorseSuccessResult = "{=BC_ChaplainWorshipSuccess}The villagers themselves mark out a plot beside the road, leaving ample grazing for all. Neighbouring villages send men to learn how it was done.",
                EndorseNeutralResult = "{=BC_ChaplainWorshipNeutral}The first roof is raised before long, though few headmen elsewhere are willing to part with their pastures.",
                EndorseFailureResult = "{=BC_ChaplainWorshipFailure}Several landholders seize the choicest ground in the name of the faithful. The elders bring their grievances to court and lay the blame at your chaplain's feet.",
                OpposeResult = "{=BC_ChaplainWorshipDeclined}The elders retain their pastures. Those wishing to attend the rites must still make the long journey to the next village.",
                AbstainSuccessResult = "{=BC_ChaplainWorshipTrialSuccess}An abandoned threshing floor proves well suited to the purpose. Other villages begin to seek out such places of their own.",
                AbstainNeutralResult = "{=BC_ChaplainWorshipTrialNeutral}The villagers agree upon a distant hillside, but few are willing to carry timber so far.",
                AbstainFailureResult = "{=BC_ChaplainWorshipTrialFailure}Ground thought to lie idle proves to have been set aside for winter grazing. The villagers pull up the stakes as quickly as the builders plant them.",
                SuccessReason = "the founding of new places of worship",
                FailureReason = "the seizure of common pastures",
                LimitedSuccessReason = "a welcome use for idle land",
                LimitedFailureReason = "a dispute over winter grazing"
            }));

            Register(CreateAdvisorIncident(Chaplaincy.Seat, Chaplaincy.Devotion, new AdvisorIncidentTemplate
            {
                EventSuffix = "petition",
                AspectId = CouncilIncidentAspects.ChaplainDevotion,
                EffectLabel = "{=BC_ChaplainDevotionEffect}the devotion gained by nobles of the ruler's faith",
                Title = "{=BC_ChaplainVigil}A Vigil at Court",
                Description = "{=BC_ChaplainVigilBody}{NAME}, your chaplain, would have the lords of the court set aside an evening each week for prayer and reflection. Some have already complained that their duties leave them little time for rest, while others seem rather more concerned with the loss of an evening's entertainment.",
                Endorse = "{=BC_ChaplainVigilYes}Let the court gather at sundown.",
                Oppose = "{=BC_ChaplainVigilNo}Each lord may choose the hour of prayer.",
                Abstain = "{=BC_ChaplainVigilTrial}Let us observe the vigil once a month.",
                EndorseSuccessResult = "{=BC_ChaplainVigilSuccess}The court gathers in such numbers that the doors of the hall must be left open. Returning to their estates, many lords establish vigils of their own.",
                EndorseNeutralResult = "{=BC_ChaplainVigilNeutral}The lords attend as commanded. A good many stay to pray even after you have taken your leave.",
                EndorseFailureResult = "{=BC_ChaplainVigilFailure}Servants are sent to keep places for absent lords. When your chaplain objects, the lords insist that the servants have as much need of prayer as their masters.",
                OpposeResult = "{=BC_ChaplainVigilDeclined}With no hour appointed for the vigil, the great hall is soon given over to feasting once more.",
                AbstainSuccessResult = "{=BC_ChaplainVigilTrialSuccess}The monthly vigil becomes an occasion for whole households to gather in prayer. Several lords ask that it be held more often.",
                AbstainNeutralResult = "{=BC_ChaplainVigilTrialNeutral}The lords observe the appointed evening faithfully enough, but give little thought to the matter between vigils.",
                AbstainFailureResult = "{=BC_ChaplainVigilTrialFailure}A dispute over which evening to set aside lasts so long that the month passes without a single vigil.",
                SuccessReason = "the observance of weekly vigils",
                FailureReason = "mockery of the court vigils",
                LimitedSuccessReason = "a well attended monthly vigil",
                LimitedFailureReason = "a quarrel over the appointed evening"
            }));

            Register(CreateAdvisorIncident(Chaplaincy.Seat, Chaplaincy.Devotion, new AdvisorIncidentTemplate
            {
                EventSuffix = "alms",
                AspectId = CouncilIncidentAspects.ChaplainDevotion,
                EffectLabel = "{=BC_ChaplainDevotionEffect}the devotion gained by nobles of the ruler's faith",
                Title = "{=BC_ChaplainAlms}The Giving of Alms",
                Description = "{=BC_ChaplainAlmsBody}{NAME}, your chaplain, laments that the great houses of the realm spare no expense upon feasts and fine garments, yet seldom remember the poor who gather beyond their gates. The chaplain asks that every noble household be encouraged to distribute alms regularly. Several lords have taken considerable offence at the suggestion.",
                Endorse = "{=BC_ChaplainAlmsYes}Those blessed with abundance ought to share it.",
                Oppose = "{=BC_ChaplainAlmsNo}Charity is a matter of conscience, not royal decree.",
                Abstain = "{=BC_ChaplainAlmsTrial}Let the royal household set an example first.",
                EndorseSuccessResult = "{=BC_ChaplainAlmsSuccess}One by one the great houses open their gates. Several lords take to serving the poor with their own hands, as their forebears once did.",
                EndorseNeutralResult = "{=BC_ChaplainAlmsNeutral}Bread is given out at many a gate. Even the lords who took offence are reluctant to be seen giving less than their neighbours.",
                EndorseFailureResult = "{=BC_ChaplainAlmsFailure}More than one lord raises a fresh levy to pay for the alms. The poor find themselves begging at the gates for the very grain they surrendered that morning.",
                OpposeResult = "{=BC_ChaplainAlmsDeclined}The offended lords return to their feasts, content to leave the matter to their own consciences.",
                AbstainSuccessResult = "{=BC_ChaplainAlmsTrialSuccess}At the sight of your household distributing bread, several great lords quietly send their stewards to learn how they might do the same.",
                AbstainNeutralResult = "{=BC_ChaplainAlmsTrialNeutral}Your household sees to the poor at your gates. The other lords are full of praise for your charity, but slow to follow your example.",
                AbstainFailureResult = "{=BC_ChaplainAlmsTrialFailure}The lords send their own petitioners to your gates, declaring that your chaplain has undertaken to feed the poor of the whole realm.",
                SuccessReason = "generosity among the great houses",
                FailureReason = "a levy laid upon the poor",
                LimitedSuccessReason = "the example of the royal household",
                LimitedFailureReason = "a dispute over the giving of alms"
            }));

            Register(CreateAdvisorIncident(Chaplaincy.Seat, Chaplaincy.Devotion, new AdvisorIncidentTemplate
            {
                EventSuffix = "fallen",
                AspectId = CouncilIncidentAspects.ChaplainDevotion,
                EffectLabel = "{=BC_ChaplainDevotionEffect}the devotion gained by nobles of the ruler's faith",
                Title = "{=BC_ChaplainFallen}The Names of the Fallen",
                Description = "{=BC_ChaplainFallenBody}{NAME}, your chaplain, has begun keeping a record of those who have fallen in service to the Crown. The chaplain proposes that their names be recited before the assembled court each year, so that the living might remember their obligations to the dead. Some fear that such remembrance will do little but revive old griefs and bitter quarrels.",
                Endorse = "{=BC_ChaplainFallenYes}None who gave their lives in our service shall be forgotten.",
                Oppose = "{=BC_ChaplainFallenNo}Let each household mourn its own dead.",
                Abstain = "{=BC_ChaplainFallenTrial}We shall begin with those lost in the last campaign.",
                EndorseSuccessResult = "{=BC_ChaplainFallenSuccess}At the reading of the names, two lords long estranged kneel side by side in memory of their sons. The court asks that the observance be kept in perpetuity.",
                EndorseNeutralResult = "{=BC_ChaplainFallenNeutral}Many houses send names for the roll. A few send only those of their kin, leaving their retainers to be remembered by others.",
                EndorseFailureResult = "{=BC_ChaplainFallenFailure}The first reading is interrupted by a lord demanding to know why a man who once fought against the Crown should be honoured beside his father. Others soon join the quarrel.",
                OpposeResult = "{=BC_ChaplainFallenDeclined}The roll is put away. Each house will keep the memory of its dead as it sees fit.",
                AbstainSuccessResult = "{=BC_ChaplainFallenTrialSuccess}Veterans come forward to supply the names of common soldiers missing from the roll. Their lords ask to hear the amended list read in full.",
                AbstainNeutralResult = "{=BC_ChaplainFallenTrialNeutral}The names of the fallen are read in solemn silence. No one speaks of extending the observance to earlier campaigns.",
                AbstainFailureResult = "{=BC_ChaplainFallenTrialFailure}The kin of those who fell in earlier wars leave the hall in protest, asking whether a man's service is forgotten as soon as the next campaign begins.",
                SuccessReason = "the remembrance of the fallen",
                FailureReason = "a quarrel over the roll of honour",
                LimitedSuccessReason = "the remembrance of fallen soldiers",
                LimitedFailureReason = "the omission of the dead of earlier wars"
            }));

            Register(CreateAdvisorIncident(Chaplaincy.Seat, Chaplaincy.Concord, new AdvisorIncidentTemplate
            {
                EventSuffix = "petition",
                AspectId = CouncilIncidentAspects.ChaplainConcord,
                EffectLabel = "{=BC_ChaplainConcordEffect}the relief from religious differences between houses",
                Title = "{=BC_ChaplainOaths}A Question of Oaths",
                Description = "{=BC_ChaplainOathsBody}Two noble houses have quarrelled over the proper manner of swearing an oath. {NAME}, your chaplain, asks that each be permitted to swear according to its own rites. Several elders warn that such a concession would cast doubt upon every oath taken before the Crown.",
                Endorse = "{=BC_ChaplainOathsYes}Both oaths shall carry equal weight before me.",
                Oppose = "{=BC_ChaplainOathsNo}We shall keep to the customs of this court.",
                Abstain = "{=BC_ChaplainOathsTrial}Let each house swear before witnesses of both faiths.",
                EndorseSuccessResult = "{=BC_ChaplainOathsSuccess}The heads of both houses exchange oaths according to their own rites and clasp hands before the court. Other lords soon follow their example.",
                EndorseNeutralResult = "{=BC_ChaplainOathsNeutral}Both houses give their word, though the elders insist that the terms be put in writing as well.",
                EndorseFailureResult = "{=BC_ChaplainOathsFailure}Several lords seize upon your ruling to question oaths sworn long ago under rites not their own. Your chaplain is beset by a host of old grievances.",
                OpposeResult = "{=BC_ChaplainOathsDeclined}The customary oath stands. One house takes it at once, while the other begs leave to consult its elders.",
                AbstainSuccessResult = "{=BC_ChaplainOathsTrialSuccess}The witnesses attest that both lords have bound themselves to the same terms. Neither house can find fault with the other's pledge.",
                AbstainNeutralResult = "{=BC_ChaplainOathsTrialNeutral}The oaths are sworn before the assembled witnesses. Neither lord is willing to do so again without them.",
                AbstainFailureResult = "{=BC_ChaplainOathsTrialFailure}Each house challenges the honour of the witnesses chosen by the other. By nightfall there are twice as many parties to the quarrel.",
                SuccessReason = "the recognition of both forms of oath",
                FailureReason = "a challenge to old oaths",
                LimitedSuccessReason = "an accord witnessed by both faiths",
                LimitedFailureReason = "a quarrel over the standing of witnesses"
            }));

            Register(CreateAdvisorIncident(Chaplaincy.Seat, Chaplaincy.Concord, new AdvisorIncidentTemplate
            {
                EventSuffix = "feast",
                AspectId = CouncilIncidentAspects.ChaplainConcord,
                EffectLabel = "{=BC_ChaplainConcordEffect}the relief from religious differences between houses",
                Title = "{=BC_ChaplainFeast}A Seat at the Feast",
                Description = "{=BC_ChaplainFeastBody}A recent feast ended in considerable unpleasantness when a visiting lord refused a dish forbidden by the customs of his faith. His host took the refusal as a deliberate insult, and their retainers nearly came to blows. {NAME}, your chaplain, proposes that the customs of every guest be respected at gatherings of the nobility.",
                Endorse = "{=BC_ChaplainFeastYes}No guest shall be asked to dishonor his faith at our table.",
                Oppose = "{=BC_ChaplainFeastNo}A guest ought to respect the hospitality of his host.",
                Abstain = "{=BC_ChaplainFeastTrial}Let us observe this courtesy at the royal table first.",
                EndorseSuccessResult = "{=BC_ChaplainFeastSuccess}The offended host invites his guest to dine again and serves him a dish from his own country. The tale is soon told at every table in the realm.",
                EndorseNeutralResult = "{=BC_ChaplainFeastNeutral}Most hosts now enquire after the customs of their guests, though a few still grumble at having to consult their cooks before issuing an invitation.",
                EndorseFailureResult = "{=BC_ChaplainFeastFailure}Every slight at table is now brought before your chaplain. What began with a single dish has become a contest over which house has suffered the greater insult.",
                OpposeResult = "{=BC_ChaplainFeastDeclined}The host considers his honour satisfied. His former guest declines the next invitation.",
                AbstainSuccessResult = "{=BC_ChaplainFeastTrialSuccess}The two lords find themselves seated beside one another at your table. By the end of the evening each has promised to dine at the other's hall.",
                AbstainNeutralResult = "{=BC_ChaplainFeastTrialNeutral}Your guests dine together without incident, though few see any reason to change the customs of their own halls.",
                AbstainFailureResult = "{=BC_ChaplainFeastTrialFailure}Your steward seats the guests at separate tables according to their faiths. Each party is convinced the other has been given the place of honour.",
                SuccessReason = "hospitality towards guests of other faiths",
                FailureReason = "a quarrel over the customs of the table",
                LimitedSuccessReason = "a reconciliation at the royal table",
                LimitedFailureReason = "a dispute over places of honour"
            }));

            Register(CreateAdvisorIncident(Chaplaincy.Seat, Chaplaincy.Concord, new AdvisorIncidentTemplate
            {
                EventSuffix = "burial_ground",
                AspectId = CouncilIncidentAspects.ChaplainConcord,
                EffectLabel = "{=BC_ChaplainConcordEffect}the relief from religious differences between houses",
                Title = "{=BC_ChaplainBurial}The Burial Ground",
                Description = "{=BC_ChaplainBurialBody}{NAME}, your chaplain, brings word of a growing dispute between two noble households. One has forbidden the burial of those of another faith upon lands under its protection, leaving several families unable to lay their dead beside their forebears. The chaplain urges you to settle the matter before grief gives way to vengeance.",
                Endorse = "{=BC_ChaplainBurialYes}Every family shall have the right to bury its dead according to its customs.",
                Oppose = "{=BC_ChaplainBurialNo}The lord of the land may determine what rites are observed there.",
                Abstain = "{=BC_ChaplainBurialTrial}Allow the burial of those whose forebears already rest there.",
                EndorseSuccessResult = "{=BC_ChaplainBurialSuccess}The lord himself opens the gates to the mourners. When the last of the dead is laid to rest, both households pledge to guard the graves together.",
                EndorseNeutralResult = "{=BC_ChaplainBurialNeutral}The burials take place without hindrance, though the two households still keep to opposite ends of the ground.",
                EndorseFailureResult = "{=BC_ChaplainBurialFailure}Several lords forbid mourners to cross their estates, claiming that your ruling says nothing of a right of passage. The dispute spreads to every road leading to the burial ground.",
                OpposeResult = "{=BC_ChaplainBurialDeclined}The lord stands upon his rights. The mourners carry their dead home by the road they came.",
                AbstainSuccessResult = "{=BC_ChaplainBurialTrialSuccess}The elders of both households walk among the graves together, naming those who lie beneath each stone. By dusk they have agreed upon a place for every family.",
                AbstainNeutralResult = "{=BC_ChaplainBurialTrialNeutral}Most families are permitted to bury their dead. A few must still seek witnesses who remember the old graves.",
                AbstainFailureResult = "{=BC_ChaplainBurialTrialFailure}Many of the older graves bear no names. The families accuse the lord of demanding proof he knows they cannot furnish.",
                SuccessReason = "peace at the burial ground",
                FailureReason = "the refusal of passage to mourners",
                LimitedSuccessReason = "an accord over ancestral graves",
                LimitedFailureReason = "a dispute over unmarked graves"
            }));
        }
    }
}
