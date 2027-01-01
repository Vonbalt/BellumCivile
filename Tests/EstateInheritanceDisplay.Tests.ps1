$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
function Read($path) { Get-Content -LiteralPath (Join-Path $root $path) -Raw }
function Check($condition, $message) {
    if (!$condition) { throw $message }
    Write-Output "PASS: $message"
}

$display = Read 'EstateInheritanceDisplay.cs'
$mixin = Read 'UI/EncyclopediaHeroFeudalTitlesMixin.cs'
$prefab = Read 'UI/EncyclopediaHeroFeudalTitlesPrefabExtension.cs'
$patch = Read 'Patches/EncyclopediaClanSuccessionPatch.cs'
$xmlText = [regex]::Match($prefab, '(?s)_document\.LoadXml\(@"(.*?)"\);').Groups[1].Value
$xml = [xml]$xmlText

Check ($patch.Contains('EstateInheritanceDisplay.BuildClanTooltip(clan)') -and
    $patch.Contains('{=BC_EstatePreview_ClanSuccessor}Clan successor:')) 'Clan row explicitly names leadership and uses the augmented tooltip.'
Check ($display.Contains('SuccessionLawHelper.BuildSuccessionLineTooltipProperties(clan)')) 'The established law and ordered clan-succession tooltip is preserved.'
Check ($display.Contains('GetPendingEstatePreviews()') -and $display.Contains('!record.Completed') -and
    $display.Contains('!share.Completed')) 'Pending rows read actual incomplete records and shares.'
Check ($display.Contains('pendingSources.Contains(source)') -and
    $display.IndexOf('pendingSources.Contains(source)') -lt $display.IndexOf('EstateInheritancePolicy.BuildProjection(source, predecessor)')) 'Active source snapshots suppress hero-page recalculation.'
Check ($display -match '(?s)if \(pending.Count > 0\).*?AddClanShares\(rows, record, true\);.*?else if.*?EstateInheritancePolicy.BuildProjection\(clan\)') 'Clan tooltips do not project over pending estates.'
Check ($display.Contains('ids.Except(delivered ?? Enumerable.Empty<string>()).Except(superseded ?? Enumerable.Empty<string>())')) 'Delivered and superseded assets are not displayed as outstanding.'
Check ($display.Contains('titleIds.Union(Outstanding(share.SovereignTransfers,') -and
    $display.Contains('share.DeliveredSovereignTransfers, share.SupersededTitles, true)')) 'Unfinished sovereign settlement remains visible after legal-title delivery.'
Check ($display.Contains('share.IsEscheat ? record.Realm?.RulingClan : share.Heir?.Clan') -and
    $display.Contains('pending ? share.Recipient : null')) 'Expected recipient houses use current heir membership or escheat; pending shares retain recorded recipients.'
Check ($display.Contains('FeudalTitleDisplayHelper.FormatTitleName(title, record.Source)') -and
    !$display.Contains('ResolveDisplayTitle') -and !$display.Contains('BC_EstatePreview_TitleRank') -and
    $display.Contains('FromPerson(record.Deceased, record.Source')) 'Inheritance uses full landed titles without duplicate holder ranks and retains predecessor houses.'
Check ($display.Contains('title.TitleType == FeudalTitleType.Barony') -and
    $display.Contains('shownBaronySettlements.Add(title.CapitalSettlementId)') -and
    $display.Contains('if (shownBaronySettlements.Contains(id))') -and
    $display.IndexOf('Outstanding(share.Titles, share.DeliveredTitles, share.SupersededTitles, pending)') -lt
        $display.IndexOf('shownBaronySettlements.Add(title.CapitalSettlementId)')) 'Only displayed baronies deduplicate fiefs, so a delivered title cannot hide pending possession.'
Check ($display.Contains('id == record.RealmCrownTitleId || id == politicalCrownId') -and
    $display.Contains('HereditaryRealmSuccession.GetLine(realm).FirstOrDefault()') -and
    $display.Contains('!share.DomesticOnly && record.PolicyVersion > 0')) 'Political crowns use realm succession while sovereign estate packages are distinctly labeled.'
Check ($display.Contains('bool sovereign = crownEstate && id == share.RootTitleId') -and
    $display.Contains('sovereign ? AssetKind.Sovereign : crownEstate ? AssetKind.CrownEstate : AssetKind.Ordinary') -and
    $display.Contains('new Asset(text.ToString(), crownEstate ? AssetKind.CrownEstate : AssetKind.Ordinary, barony?.TitleId)') -and
    $display.Contains('Select(asset => asset.Label)')) 'Structured asset kinds distinguish sovereign roots from Crown estates while retaining clan tooltip labels.'
Check ($display -match '(?s)pending.Any\(record => record.PolicyVersion == 0\)\s*\? new TextObject\("\{=BC_EstatePreview_LegacyPending\}.*?: new TextObject\("\{=BC_EstatePreview_SameRealm\}') 'Legacy pending allocations use a preservation caveat instead of a contradictory current-rule statement.'
Check ($display.Contains('private const int TooltipAssetLimit = 5;') -and
    $display.Contains('assets.Take(TooltipAssetLimit)') -and $display.Contains('assets.Count - TooltipAssetLimit') -and
    $display.Contains('group.SelectMany(share => GetAssets(record, share, pending))')) 'Tooltips cap combined beneficiary packages at five assets plus a remaining count.'
$heroShares = [regex]::Match($display, '(?s)private static void AddHeroShares\(.*?(?=private static void AddClanShares)').Value
Check ($heroShares.Contains('foreach (Asset asset in assets)') -and $heroShares -notmatch 'SummarizeAssets|\.Take\(') 'Hero-page inheritance retains every asset.'
Check ($display.Contains('new HeroTitleLinkVM(asset.Name, string.Empty, asset.TitleId, context: hint)') -and
    $display.Contains('{=BC_EstatePreview_HeroHint}{KIND} - {SOURCE}')) 'Hero entries show bare title names with context in a native hover hint.'
Check ($display.Contains('BC_EstatePreview_SameRealm') -and $display.Contains('BC_EstatePreview_Caveat')) 'Same-realm ordinary-land restrictions and current-circumstances caveats are present.'
Check ($display -notmatch 'DailyTick|HourlyTick|RegisterEvents|\.Shares\.Add\(|share\.\w+\s*=(?!=)|record\.\w+\s*=(?!=)') 'Presentation has no scheduled scans or estate mutations.'

$refresh = $mixin.Substring($mixin.IndexOf('public override void OnRefresh()'))
Check (([regex]::Matches($refresh, 'EstateInheritanceDisplay.BuildHeroEntries\(_hero\)')).Count -eq 1 -and
    $refresh.IndexOf('EstateInheritanceDisplay.BuildHeroEntries(_hero)') -lt
        $refresh.IndexOf('if (_hero?.Clan == null) return;') -and
    $refresh.IndexOf('if (_hero?.Clan == null) return;') -lt $refresh.IndexOf('if (_hero.Clan.Leader != _hero) return;')) 'Inheritance is built once per refresh before the clan and clan-leader guards.'
Check ($refresh.Contains('BellumInheritance.Clear()') -and $refresh.Contains('HasBellumInheritance = BellumInheritance.Count > 0')) 'Refresh clears old inheritance rows and updates empty-state visibility.'
Check ($xml.SelectNodes("//ListPanel[@IsVisible='@HasBellumInheritance']").Count -eq 1 -and
    $xml.SelectNodes("//GridWidget[@DataSource='{BellumInheritance}' and @ColumnCount='2']").Count -eq 1 -and
    $xml.SelectNodes("//*[@Text='@BellumInheritanceCaveat']").Count -eq 0) 'Prefab binds the two-column inheritance section without a repeated caveat.'
$labels = $xml.SelectNodes("//GridWidget[@DataSource='{BellumInheritance}']//TextWidget")
Check ($labels.Count -eq 1 -and $labels[0].Text -eq '@Definition' -and @($labels | Where-Object {
    $_.WidthSizePolicy -ne 'StretchToParent' -or $_.HeightSizePolicy -ne 'CoverChildren'
}).Count -eq 0 -and $xml.SelectNodes("//GridWidget[@DataSource='{BellumInheritance}']//HintWidget[@DataSource='{Hint}']").Count -eq 1) 'Each compact inheritance cell wraps its title and exposes provenance through a hover target.'
$link = $labels[0].ParentNode.ParentNode
Check ($labels[0].DoNotAcceptEvents -eq 'true' -and $link.LocalName -eq 'ButtonWidget' -and
    $link.DoNotAcceptEvents -ne 'true' -and $link.Children.HintWidget.SuggestedHeight -eq '0') 'Inheritance hover reaches the button without a hint stretching its row.'
Check ($xml.SelectNodes("//*[@Id='AlliesDivider']").Count -eq 1 -and
    !($xml.SelectNodes('//*[@Id]') | Group-Object Id | Where-Object Count -gt 1)) 'The vanilla allies divider remains and prefab IDs are unique.'
$ids = [regex]::Matches($display, '\{=([^}]+)\}') | ForEach-Object { $_.Groups[1].Value }
Check (@($ids | Where-Object { $_ -notlike 'BC_EstatePreview_*' -and $_ -notin @('BC_Grant_Received','BC_Grant_ReceivedFrom') }).Count -eq 0) 'Estate display strings use preview keys or the two existing advance-receipt labels.'
Check ($heroShares.Contains('BranchProspect(share)') -and $display.Contains('BranchProspect(branch)') -and
    $display.Contains('BC_EstatePreview_BranchExpected') -and $display.Contains('BC_EstatePreview_BranchFounded')) 'Both hero and house distinguish a projected marital branch from a founded house.'
$strings = [xml](Read 'ModuleData/Languages/EN/strings.xml')
$sources = $display + (Read 'UI/EncyclopediaHeroFeudalTitlesMixin.cs') + (Read 'Patches/EncyclopediaClanSuccessionPatch.cs') + (Read 'Behaviors/PartitionCrossClanInheritance.cs')
$localized = [regex]::Matches($sources, '"\{=(BC_Estate(?:Preview|Inheritance)_[^}]+)\}([^"\r\n]*)"')
foreach ($match in $localized) {
    $id = $match.Groups[1].Value
    $nodes = $strings.SelectNodes("//string[@id='$id']")
    if ($nodes.Count -ne 1 -or $nodes[0].text -cne $match.Groups[2].Value) {
        throw "Missing, duplicated, or mismatched localization for $id"
    }
}
Check ($localized.Count -ge 30) 'All estate UI and notification IDs have unique matching English text and placeholders.'
Write-Output 'Source/XML contracts only; no live engine UI rendering or campaign behavior is verified.'
