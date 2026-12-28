# Builds the website's legal pages from the canonical documents in legal\ (LEG-06), so the published wording is
# always exactly the approved text.
#
#   build-legal-pages.ps1            approved documents only: writes docs\terms\, docs\privacy\ (current page, a
#                                    permanent page per version, and the exact text as .md for hash checks)
#   build-legal-pages.ps1 -Preview   drafts too, into legal-preview\ (git-ignored) for the owner to review; never docs\
#
# The site has no scripts beyond the light/dark switch, no tracking and no external resources.
param([switch]$Preview)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$m = Get-Content -Raw -Encoding UTF8 (Join-Path $root "legal\manifest.json") | ConvertFrom-Json
$docs = @($m.documents)
# every manifest value that goes into a page or a path is a plain value (G08): anything else stops the build
foreach ($d in $docs) {
    if ($d.kind -cnotmatch '^(terms|privacy)$' -or $d.version -notmatch '^\d{1,3}\.\d{1,3}$' -or $d.language -cnotmatch '^[a-z]{2}(-[A-Z]{2})?$' -or
        $d.status -cnotmatch '^(approved|draft)$' -or ($d.status -eq "approved" -and $d.effectiveDate -notmatch '^\d{4}-\d{2}-\d{2}$') -or $d.sha256 -cnotmatch '^[0-9a-f]{64}$') {
        throw "legal\manifest.json has a value that is not allowed ($($d.kind) $($d.version))"
    }
}
$u = New-Object Text.UTF8Encoding($false)
$outRoot = if ($Preview) { Join-Path $root "legal-preview" } else { Join-Path $root "docs" }

if (-not $Preview) {
    $drafts = @($docs | Where-Object { $_.status -ne "approved" })
    if ($drafts.Count -gt 0 -and @($docs | Where-Object { $_.status -eq "approved" }).Count -eq 0) {
        Write-Host "No approved legal documents yet: nothing written to docs\. Use -Preview to review the drafts."
        exit 1
    }
    $docs = @($docs | Where-Object { $_.status -eq "approved" })
}

function Esc([string]$s) { [Net.WebUtility]::HtmlEncode($s) }
function Inline([string]$s) {
    $s = Esc $s
    $s = [regex]::Replace($s, '\*\*(.+?)\*\*', '<strong>$1</strong>')
    $s = [regex]::Replace($s, '`([^`]+)`', '<code>$1</code>')
    $s = [regex]::Replace($s, '(https://[A-Za-z0-9./_\-#?=&;%]+[A-Za-z0-9/_\-#=])', '<a href="$1">$1</a>')
    return $s
}
function Slug([string]$s) { ($s.ToLowerInvariant() -replace '[^a-z0-9]+', '-').Trim('-') }

# Markdown (the small subset the legal documents use) to HTML; every word is kept
function Render([string]$md, [ref]$toc) {
    $sb = New-Object Text.StringBuilder
    $para = New-Object Collections.Generic.List[string]
    $list = $null
    $flushPara = {
        if ($para.Count -gt 0) { [void]$sb.Append("<p>" + ($para -join "<br>`n") + "</p>`n"); $para.Clear() }
    }
    $flushList = { if ($list) { [void]$sb.Append("</$list>`n"); Set-Variable -Name list -Value $null -Scope 1 } }
    foreach ($raw in $md.Split("`n")) {
        $line = $raw.TrimEnd()
        if ($line -eq "") { & $flushPara; if ($list) { [void]$sb.Append("</$list>`n"); $list = $null }; continue }
        if ($line -eq "---") { & $flushPara; [void]$sb.Append("<hr>`n"); continue }
        if ($line.StartsWith("# ")) { & $flushPara; [void]$sb.Append("<h1>" + (Inline $line.Substring(2)) + "</h1>`n"); continue }
        if ($line.StartsWith("## ")) {
            & $flushPara
            $t = $line.Substring(3); $id = Slug $t
            $toc.Value += , @($id, $t)
            [void]$sb.Append("<h2 id=`"$id`">" + (Inline $t) + "</h2>`n"); continue
        }
        if ($line -match '^- (.*)$') {
            & $flushPara
            if ($list -ne "ul") { if ($list) { [void]$sb.Append("</$list>`n") }; [void]$sb.Append("<ul>`n"); $list = "ul" }
            [void]$sb.Append("<li>" + (Inline $Matches[1]) + "</li>`n"); continue
        }
        if ($line -match '^(\d+)\. (.*)$' -and $para.Count -eq 0) {
            if ($list -ne "ol") { if ($list) { [void]$sb.Append("</$list>`n") }; [void]$sb.Append("<ol start=`"$($Matches[1])`">`n"); $list = "ol" }
            [void]$sb.Append("<li>" + (Inline $Matches[2]) + "</li>`n"); continue
        }
        if ($list) { [void]$sb.Append("</$list>`n"); $list = $null }
        $para.Add((Inline $line))
    }
    & $flushPara
    if ($list) { [void]$sb.Append("</$list>`n") }
    return $sb.ToString()
}

function Page($d, [string]$depth, [bool]$isCurrent, $versions) {
    $bytes = [IO.File]::ReadAllBytes((Join-Path $root ($d.path -replace '/', '\')))
    $hash = -join ([Security.Cryptography.SHA256]::Create().ComputeHash($bytes) | ForEach-Object { $_.ToString("x2") })
    if ($hash -ne $d.sha256) { throw "$($d.kind) $($d.version): the text does not match the manifest" }
    $md = $u.GetString($bytes)
    $toc = @()
    $body = Render $md ([ref]$toc)
    $title = if ($d.kind -eq "terms") { "GlucoWin Terms and Conditions" } else { "GlucoWin Privacy Policy" }
    $date = if ($d.status -eq "approved") { $d.effectiveDate } else { "not in effect (draft)" }
    $lang = [Globalization.CultureInfo]::GetCultureInfo($d.language).EnglishName
    $canonical = "https://glucowin.macuha.com/$($d.kind)/v$($d.version)/"
    $draft = if ($d.status -ne "approved") { "<div class=`"draft`">PREVIEW OF A DRAFT: not published, not in effect, not for distribution.</div>`n" } else { "" }
    $robots = if ($d.status -ne "approved") { "<meta name=`"robots`" content=`"noindex, nofollow`">`n" } else { "" }
    $tocHtml = ($toc | ForEach-Object { "<li><a href=`"#$($_[0])`">" + (Esc $_[1]) + "</a></li>" }) -join "`n"
    $verList = ($versions | ForEach-Object {
        $vd = if ($_.status -eq "approved") { "effective " + $_.effectiveDate } else { "draft" }
        "<li><a href=`"$depth$($d.kind)/v$($_.version)/`">Version $($_.version)</a> ($vd)" + $(if ($_.current) { ", current" } else { "" }) + "</li>"
    }) -join "`n"
    $other = if ($d.kind -eq "terms") { "<a href=`"${depth}privacy/`">Privacy Policy</a>" } else { "<a href=`"${depth}terms/`">Terms and Conditions</a>" }
    # The page's one script and a Content-Security-Policy (G09) that lets only that exact script run: no other
    # script, no outside files, no forms. The site is dark unless the visitor chose light on it (the saved "theme"
    # is shared with the homepage); the computer's or browser's colour setting is never used.
    $themeJs = @'

  (function () {
    var d = document.documentElement, t = null;
    try { t = localStorage.getItem("theme"); } catch (e) {}
    d.setAttribute("data-theme", t === "light" ? "light" : "dark");
    document.addEventListener("DOMContentLoaded", function () {
      var b = document.getElementById("theme");
      if (!b) return;
      function show() {
        var l = d.getAttribute("data-theme") === "light" ? "Switch to dark theme" : "Switch to light theme";
        b.setAttribute("aria-label", l); b.title = l;
      }
      b.addEventListener("click", function () {
        var next = d.getAttribute("data-theme") === "light" ? "dark" : "light";
        d.setAttribute("data-theme", next);
        try { localStorage.setItem("theme", next); } catch (e) {}
        show();
      });
      b.hidden = false;
      show();
    });
  })();

'@
    $themeJs = $themeJs.Replace("`r`n", "`n")
    $jsHash = [Convert]::ToBase64String([Security.Cryptography.SHA256]::Create().ComputeHash($u.GetBytes($themeJs)))
    $sun = '<svg class="sun" aria-hidden="true" focusable="false" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M6.34 17.66l-1.41 1.41M19.07 4.93l-1.41 1.41"/></svg>'
    $moon = '<svg class="moon" aria-hidden="true" focusable="false" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M20.985 12.486a9 9 0 1 1-9.473-9.472c.405-.022.617.46.402.803a6 6 0 0 0 8.268 8.268c.344-.215.825-.004.803.401"/></svg>'
    return @"
<!DOCTYPE html>
<html lang="$($d.language)" data-theme="dark">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'sha256-$jsHash'; style-src 'self' 'unsafe-inline'; img-src 'self'; font-src 'self'; base-uri 'none'; form-action 'none'">
<meta name="color-scheme" content="dark">
$robots<title>$title (version $($d.version))</title>
<link rel="canonical" href="$canonical">
<link rel="icon" type="image/png" href="${depth}logo.png">
<script>$themeJs</script>
<style>
  @font-face { font-family: Manrope; src: url(${depth}fonts/manrope-latin-wght-normal.woff2) format("woff2"); font-weight: 200 800; font-display: swap; }
  :root { --bg: #0a1016; --card: #111a23; --border: #23323c; --text: #f5f9fb; --dim: #acbbc8; --cyan: #56e7ba; color-scheme: dark; background: var(--bg); }
  :root[data-theme="light"] { --bg: #fbfdfc; --card: #ffffff; --border: #dce6e6; --text: #10212d; --dim: #506475; --cyan: #00755d; color-scheme: light; }
  * { box-sizing: border-box; }
  body { margin: 0; background: var(--bg); color: var(--text); font: 500 17px/1.65 Manrope, "Segoe UI", system-ui, -apple-system, Roboto, sans-serif; }
  a { color: var(--cyan); text-underline-offset: 3px; } code { font-size: .92em; }
  :focus-visible { outline: 3px solid var(--cyan); outline-offset: 3px; border-radius: 4px; }
  #theme { width: 40px; height: 40px; border-radius: 10px; border: 1px solid var(--border); background: var(--card); color: var(--text); display: grid; place-items: center; cursor: pointer; padding: 0; }
  #theme[hidden] { display: none; }
  #theme:hover { border-color: var(--cyan); }
  #theme svg { width: 20px; height: 20px; }
  #theme .moon, :root[data-theme="light"] #theme .sun { display: none; }
  :root[data-theme="light"] #theme .moon { display: block; }
  .wrap { max-width: 860px; margin: 0 auto; padding: 0 22px; }
  nav { border-bottom: 1px solid var(--border); }
  nav .wrap { display: flex; flex-wrap: wrap; align-items: center; gap: 18px; min-height: 60px; }
  .brand { display: flex; align-items: center; gap: 10px; color: var(--text); font-weight: 600; font-size: 19px; text-decoration: none; }
  .brand img { width: 30px; height: 30px; }
  .beta { font-size: 12px; font-weight: 700; letter-spacing: .04em; border: 1px solid var(--border); color: var(--dim); border-radius: 6px; padding: 1px 7px; }
  nav .links { margin-left: auto; display: flex; flex-wrap: wrap; gap: 16px; font-size: 15px; }
  .meta { background: var(--card); border: 1px solid var(--border); border-radius: 12px; padding: 14px 18px; margin: 26px 0; font-size: 15px; color: var(--dim); }
  .meta b { color: var(--text); }
  .meta .hash { font-family: Consolas, monospace; font-size: 13px; word-break: break-all; }
  .draft { background: #962828; color: #fff; font-weight: 700; padding: 10px 16px; border-radius: 10px; margin-top: 22px; }
  details { margin: 0 0 24px; } summary { cursor: pointer; font-weight: 600; }
  h1 { font-size: 32px; line-height: 1.25; margin: 26px 0 10px; } h2 { font-size: 22px; margin: 34px 0 8px; scroll-margin-top: 12px; }
  footer { border-top: 1px solid var(--border); margin-top: 48px; padding: 22px 0 40px; font-size: 14px; color: var(--dim); }
  @media (max-width: 560px) { body { font-size: 16px; } h1 { font-size: 26px; } }
</style>
</head>
<body>
<nav><div class="wrap">
  <a class="brand" href="$depth"><img src="${depth}logo.png" alt="" width="30" height="30">GlucoWin <span class="beta">PUBLIC BETA</span></a>
  <div class="links"><a href="$depth">Home</a><a href="${depth}terms/">Terms</a><a href="${depth}privacy/">Privacy</a><a href="https://github.com/marhgilbm/GlucoWin/releases/latest">Download</a></div>
  <button id="theme" type="button" aria-label="Switch to light theme" title="Switch to light theme" hidden>$sun$moon</button>
</div></nav>
<main class="wrap" data-sha256="$hash">
$draft<div class="meta">
  <b>$title</b><br>
  Version <b>$($d.version)</b> &middot; Effective date: <b>$date</b> &middot; Language: <b>$lang</b><br>
  Permanent link: <a href="$canonical">$canonical</a> &middot; <a href="$depth$($d.kind)/v$($d.version)/$($d.language).md">exact text</a> (UTF-8, LF line endings)<br>
  SHA-256 of the exact text: <span class="hash">$hash</span>
</div>
<details><summary>Contents</summary><ol>
$tocHtml
</ol></details>
$body
<h2 id="versions">All versions</h2>
<ul>
$verList
</ul>
</main>
<footer><div class="wrap">
  $other &middot; <a href="https://github.com/marhgilbm/GlucoWin/blob/main/SECURITY.md">Report a security issue privately</a> &middot; <a href="$depth">glucowin.macuha.com</a><br>
  Supplementary informational display only. Not for diagnosis, treatment decisions, primary monitoring or emergency alerts. In an emergency, contact your local emergency services, not GlucoWin or GitHub.
</div></footer>
</body>
</html>
"@
}

$written = @()
foreach ($kind in "terms", "privacy") {
    $versions = @($docs | Where-Object { $_.kind -eq $kind } | Sort-Object { [version]$_.version })
    foreach ($d in $versions) {
        $dir = Join-Path $outRoot "$kind\v$($d.version)"
        $f = Join-Path $dir "index.html"
        if (-not $Preview -and (Test-Path $f) -and -not (Get-Content -Raw -Encoding UTF8 $f).Contains("data-sha256=`"$($d.sha256)`"")) {
            throw "$f exists for other text: an approved version's page is never replaced"
        }
        New-Item -ItemType Directory -Force $dir | Out-Null
        [IO.File]::WriteAllBytes($f, $u.GetBytes((Page $d "../../" $d.current $versions).Replace("`r`n", "`n")))
        Copy-Item -LiteralPath (Join-Path $root ($d.path -replace '/', '\')) (Join-Path $dir "$($d.language).md") -Force
        $written += $f
        if ($d.current) {
            New-Item -ItemType Directory -Force (Join-Path $outRoot $kind) | Out-Null
            $cf = Join-Path $outRoot "$kind\index.html"
            [IO.File]::WriteAllBytes($cf, $u.GetBytes((Page $d "../" $true $versions).Replace("`r`n", "`n")))
            $written += $cf
        }
    }
}
if ($Preview) { Copy-Item -LiteralPath (Join-Path $root "docs\logo.png") (Join-Path $outRoot "logo.png") -Force }
$written | ForEach-Object { Write-Host ("written: " + $_.Substring($root.Length + 1)) }
