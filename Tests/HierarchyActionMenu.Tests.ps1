$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
[xml]$grant = Get-Content -Raw (Join-Path $root 'GUI/Prefabs/KingdomManagement/Hierarchy/BellumHouseGrant.xml')
$grantVM = Get-Content -Raw (Join-Path $root 'UI/Grants/HouseGrantWindow.cs')
[xml]$panel = Get-Content (Join-Path $root 'GUI/Prefabs/KingdomManagement/Hierarchy/BellumHierarchyPanel.xml') -Raw
[xml]$node = Get-Content (Join-Path $root 'GUI/Prefabs/KingdomManagement/Hierarchy/BellumHierarchyTitleTreeNode.xml') -Raw
[xml]$strings = Get-Content (Join-Path $root 'ModuleData/Languages/EN/strings.xml') -Raw
$overlay = $panel.SelectSingleNode('//*[@Id="TitleActionOverlay"]')
foreach ($attribute in $grant.SelectNodes('//@*')) {
    if ($attribute.Name.StartsWith('Command.')) {
        if (!$grantVM.Contains("public void $($attribute.Value)()")) { throw "Missing grant command $attribute" }
    } elseif ($attribute.Value.StartsWith('@') -or $attribute.Name -eq 'DataSource') {
        $binding = $attribute.Value.Trim([char[]]'@{}')
        if ($attribute.OwnerElement.DataSource -in @('{Portrait}', '{BannerVisual}') -and
            $binding -in @('Id', 'TextureProviderName', 'AdditionalArgs')) { continue }
        if ($grantVM -notmatch "\[DataSourceProperty\]\s+public\s+\S+\s+$binding\b") { throw "Missing grant binding $binding" }
    }
}
if (!$grant.SelectSingleNode('//*[@Command.Click="ExecuteConfirm" and @IsDisabled="@Disabled"]') -or
    !$grant.SelectSingleNode('//*[@Text="@Reason"]') -or !$grant.SelectSingleNode('//*[@IsSelected="@Include"]')) {
    throw 'Grant preview must explain disabled confirmation and bind the package toggle.'
}
foreach ($group in @('Vassals','Family','Retainers')) {
    $radio = $grant.SelectSingleNode("//ButtonWidget[@ButtonType='Radio' and @Command.Click='Execute$group' and @IsSelected='@$group']")
    if (!$radio.SelectSingleNode(".//*[@IsVisible='@$group']")) { throw "Missing grant category indicator for $group" }
}
$pick = $grant.SelectSingleNode('//ButtonWidget[@Command.Click="ExecuteChoose"]')
if (!$pick.SelectSingleNode('.//ImageIdentifierWidget[@DataSource="{Portrait}" and @SuggestedWidth="100" and @SuggestedHeight="74"]') -or
    !$pick.SelectSingleNode('.//*[@IsVisible="@ShowBabyPortrait"]/following-sibling::MaskedTextureWidget[@DataSource="{BannerVisual}"]') -or
    !$pick.SelectSingleNode('.//TextWidget[@IsVisible="@ShowTitle" and @Text="@Label"]') -or
    $pick.'Command.HoverBegin' -ne 'ExecuteBeginHint' -or $pick.'Command.HoverEnd' -ne 'ExecuteEndHint') {
    throw 'Recipient portraits, banner layering, tooltip events and dialogue title choices must coexist.'
}
if ($grant.SelectNodes('//ScrollablePanel').Count -ne 2 -or
    !$grant.SelectSingleNode('//*[@Id="GrantTerms"]//ScrollablePanel//RichTextWidget[@Text="@RelationText"]/following-sibling::*[1][@Text="@Reason"]') -or
    $grant.SelectSingleNode('//ScrollablePanel//*[@Text="@Gold" or @Text="@Influence" or @Command.Click="ExecuteConfirm"]')) {
    throw 'Both grant panes scroll separately; the relation preview goes just before the reason, with payment and confirmation outside.'
}
if (!$grant.SelectSingleNode('//RichTextWidget[@Text="@RelationText" and @Brush="Clan.MarriagePopup.Paragraph.Text"]') -or
    !$grantVM.Contains('<a style=\"IncreaseStyle\">+{gain}</a>')) {
    throw 'The grant gain needs the green IncreaseStyle defined by the marriage paragraph brush.'
}
foreach ($scroll in $grant.SelectNodes('//ScrollablePanel')) {
    $id = $scroll.VerticalScrollbar.Split('\')[1]
    $bar = $scroll.ParentNode.SelectSingleNode("./ScrollbarWidget[@Id='$id']")
    if (!$bar -or !$bar.SelectSingleNode(".//ImageWidget[@Id='$($bar.Handle)']")) { throw "Missing grant scrollbar or handle $id" }
}
$grantSources = @('Behaviors/FeudalGrantPlan.cs','Behaviors/HouseGrantDelivery.cs','Behaviors/FamilyGrantDialogues.cs',
    'UI/Grants/HouseGrantWindow.cs','EstateInheritanceDisplay.cs','UI/VanillaTabs/Kingdoms/Hierarchy/HierarchyTitleNodeVM.cs')
foreach ($source in $grantSources) {
    foreach ($m in [regex]::Matches((Get-Content -Raw (Join-Path $root $source)), '\{=(BC_Grant_\w+)\}([^"]*)"')) {
        $id = $m.Groups[1].Value
        $entry = $strings.SelectNodes("//string[@id='$id']")
        if ($entry.Count -ne 1 -or $entry[0].text -cne $m.Groups[2].Value) { throw "Incorrect grant localization $id" }
    }
}
if (!$overlay -or $overlay.SelectSingleNode('ancestor::*[@ClipContents="true"]')) { throw 'Menu must be outside clipped tree.' }
if ($overlay.NextSibling) { throw 'Overlay must render after the hierarchy.' }
if ($panel.SelectSingleNode('//*[@Id="HierarchyActionClipRect"]')) { throw 'Legacy bottom bar remains.' }
$menu = $overlay.SelectSingleNode('.//*[@Id="TitleActionMenu"]')
if ($menu.DataSource -ne '{SelectedTitle}') { throw 'Menu must target the selected title.' }
$hints = @{ Challenge='Challenge'; Claim='Claim'; Renounce='Renounce'; Usurp='Usurp'; Revoke='Revocation'; Form='Formation'; Service='Service'; Grant='Grant'; Rename='Rename'; Dissolve='Dissolution' }
foreach ($command in $hints.Keys) {
    $matches = $menu.SelectNodes(".//HierarchyActionButtonWidget[@Command.Click='Execute$command']")
    if ($matches.Count -ne 1) { throw "Missing or duplicate action: $command" }
    $expected = '{' + $hints[$command] + 'Hint}'
    $enabledHint = $matches[0].SelectSingleNode('Children/HintWidget')
    $disabledHint = $matches[0].ParentNode.SelectSingleNode('HintWidget')
    foreach ($hint in @($enabledHint, $disabledHint)) {
        if (!$hint -or $hint.DataSource -ne $expected -or
            $hint.GetAttribute('Command.HoverBegin') -ne 'ExecuteBeginHint' -or
            $hint.GetAttribute('Command.HoverEnd') -ne 'ExecuteEndHint') { throw "Incomplete enabled or disabled tooltip: $command" }
    }
}
foreach ($command in @('Grant','Revoke')) {
    $row = $menu.SelectSingleNode(".//HierarchyActionButtonWidget[@Command.Click='Execute$command']").ParentNode.ParentNode
    if ($row.HasAttribute('IsVisible')) { throw "Lordship action must not be hidden on personal grants: $command" }
}
foreach ($command in @('Claim','Usurp','Service','Rename','Dissolve')) {
    $row = $menu.SelectSingleNode(".//HierarchyActionButtonWidget[@Command.Click='Execute$command']").ParentNode.ParentNode
    if ($row.IsVisible -ne '@IsTitleNode') { throw "Title-only action must stay hidden on lordships: $command" }
}
$revoke = $menu.SelectSingleNode(".//HierarchyActionButtonWidget[@Command.Click='ExecuteRevoke']")
if ($revoke.IsEnabled -ne '@IsRevocationEnabled' -or
    $revoke.ParentNode.SelectSingleNode('HintWidget').DataSource -ne '{RevocationHint}') {
    throw 'Revocation availability and tooltip must share the selected title preview.'
}
$view = Get-Content (Join-Path $root 'UI/VanillaTabs/Kingdoms/Hierarchy/HierarchyTitleNodeVM.cs') -Raw
if ($view -notmatch 'IsRevocationEnabled\s*=\s*revocation\.CanRevoke' -or
    $view -notmatch 'RevocationHint\s*=\s*new HintViewModel\(BuildRevocationHint\(revocation\)\)') {
    throw 'Hierarchy revocation must bind both its disabled state and hint from the same preview.'
}
$usurp = $menu.SelectSingleNode(".//HierarchyActionButtonWidget[@Command.Click='ExecuteUsurp']")
if ($usurp.IsEnabled -ne '@IsUsurpEnabled' -or $view -notmatch 'IsUsurpEnabled\s*=\s*usurpation\.CanUsurp' -or
    $view -notmatch 'UsurpHint\s*=\s*new HintViewModel\(BuildUsurpHint\(usurpation\)\)') {
    throw 'Hierarchy usurpation must bind both its disabled state and hint from the same preview.'
}
foreach ($id in @('BC_Hierarchy_UsurpIndependentBranchCount', 'BC_Hierarchy_ActionReasonUsurpIndependentControl', 'BC_Hierarchy_ActionReasonCrownHeldTitle')) {
    if ($strings.SelectNodes("//string[@id='$id']").Count -ne 1) { throw "Missing or duplicate usurpation localization: $id" }
}
$slot = $node.SelectSingleNode('//*[@Id="ButtonContainer"]')
if ($slot.HeightSizePolicy -ne 'Fixed') { throw 'Selection must not change node height.' }
if (!$slot.SelectSingleNode('.//HierarchyOptionsButtonWidget[@IsVisible="@IsSelected"]')) { throw 'Options must be selection-only.' }
if ($strings.SelectNodes('//string[@id="BC_Hierarchy_TitleOptions"]').Count -ne 1) { throw 'Options localization invalid.' }
if ($node.Prefab.Window.FirstChild.Name -ne 'HierarchyTitleTreeNodeWidget') { throw 'Hierarchy must use scoped dynamic connector cleanup.' }
'Hierarchy action menu structure checks passed (10 commands, lordship visibility, enabled/disabled tooltip bindings, overlay layering, fixed node slot, dynamic tree widget).'
