$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
[xml]$concepts = Get-Content (Join-Path $root 'ModuleData/bellum_concepts.xml') -Raw
[xml]$strings = Get-Content (Join-Path $root 'ModuleData/Languages/EN/strings.xml') -Raw
[xml]$module = Get-Content (Join-Path $root '_Module/SubModule.xml') -Raw
[xml]$project = Get-Content (Join-Path $root 'BellumCivile.csproj') -Raw
$nodes = @($concepts.Concepts.Concept)
if ($nodes.Count -ne 35) { throw 'Expected 35 shipped articles.' }
foreach ($attribute in @('id', 'link_id')) {
    if (@($nodes | ForEach-Object { $_.$attribute } | Select-Object -Unique).Count -ne $nodes.Count) {
        throw "Duplicate $attribute."
    }
}
$links = @($nodes | ForEach-Object { $_.link_id })
foreach ($node in $nodes) {
    $key = $node.id -creplace '^bc_concept_', ''
    if ($node.id -cnotmatch '^bc_concept_[a-z0-9_]+$' -or $node.group -cne 'BellumCivile' -or
        $node.link_id -cne ('BC_CONCEPT_' + $key.ToUpperInvariant() + '_LINK')) {
        throw "Invalid article identity/group: $($node.id)"
    }
    foreach ($pair in @(@('title', 'Title'), @('text', 'Text'))) {
        $field = $pair[0]
        $id = 'BC_Concept_' + $key + '_' + $pair[1]
        $prefix = '{=' + $id + '}'
        if (!$node.$field.StartsWith($prefix, [StringComparison]::Ordinal) -or $node.$field.Length -eq $prefix.Length) {
            throw "Missing fallback text: $($node.id)/$field"
        }
        $entry = @($strings.SelectNodes("//string[@id='$id']"))
        if ($entry.Count -ne 1 -or $entry[0].text -cne $node.$field.Substring($prefix.Length)) {
            throw "Missing/mismatched localization: $id"
        }
    }
    $text = $node.text.Substring($node.text.IndexOf('}') + 1)
    if ($text -match '\]\(#|^###|\*\*') { throw "Unconverted Markdown: $($node.id)" }
    foreach ($token in [regex]::Matches($text, '\{([^}]+)\}')) {
        if ($token.Groups[1].Value -cne 'newline' -and $token.Groups[1].Value -cnotin $links) {
            throw "Unresolved text variable: $($token.Value)"
        }
    }
}
foreach ($topic in @('village_lordships_and_retainers', 'betrothals', 'exile_and_asylum', 'defensive_pacts_and_threat', 'war_will_and_strategic_ambition')) {
    if (('bc_concept_' + $topic) -cnotin $nodes.id) { throw "Missing article: $topic" }
}
if (Test-Path (Join-Path $root 'docs/encyclopedia-articles-draft.md')) {
    . (Join-Path $PSScriptRoot 'ConceptArticleSource.ps1')
    foreach ($article in (Get-BellumConceptArticles -Root $root)) {
        $node = $concepts.SelectSingleNode("//Concept[@id='$($article.Id)']")
        if ($null -eq $node -or $node.title -cne ('{=' + $article.TitleKey + '}' + $article.Title) -or
            $node.text -cne ('{=' + $article.TextKey + '}' + $article.Text)) {
            throw "Manuscript mismatch: $($article.Id)"
        }
    }
}
$overview = $nodes | Where-Object { $_.id -ceq 'bc_concept_bellum_civile' }
foreach ($node in $nodes | Where-Object { $_ -ne $overview }) {
    if (!$overview.text.Contains('{' + $node.link_id + '}')) { throw "Missing index entry: $($node.id)" }
    if (!$node.text.Contains('{' + $overview.link_id + '}')) { throw "Missing return link: $($node.id)" }
}
$filter = @($strings.SelectNodes('//string') | Where-Object { $_.id -ceq 'BC_Concept_Filter' })
if ($filter.Count -ne 1 -or $filter[0].text -cne 'Bellum Civile') { throw 'Invalid filter localization.' }
$registration = @($module.Module.Xmls.XmlNode | Where-Object { $_.XmlName.id -ceq 'Concepts' -and $_.XmlName.path -ceq 'bellum_concepts' })
if ($registration.Count -ne 1) { throw 'Concepts module registration missing or duplicated.' }
$modes = @($registration[0].IncludedGameTypes.GameType | ForEach-Object { $_.value })
if ('Campaign' -cnotin $modes -or 'CampaignStoryMode' -cnotin $modes) { throw 'Both campaign modes must load concepts.' }
if (!($project.SelectNodes('//Content') | Where-Object { $_.Include -eq 'ModuleData\bellum_concepts.xml' })) {
    throw 'Concept file missing from project content.'
}
Write-Output 'PASS: 35 articles, 71 localized strings, overview and return links, and both campaign registrations validated.'
