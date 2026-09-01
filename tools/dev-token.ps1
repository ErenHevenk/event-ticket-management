# ---------------------------------------------------------------------------
# Mints an access token for a seeded account, so the API can be exercised before
# the authentication feature exists.
#
#   powershell -File tools\dev-token.ps1 -Email organizer@eventticket.local
#
# It reads the same signing key the API reads from user-secrets, looks the user
# up in the running database, and prints a token you can paste into Swagger.
#
# DEVELOPMENT ONLY. This is a stand-in for the login endpoint, not a substitute
# for it: it does not check a password and it is not wired into the application.
# Delete it once the authentication feature can issue tokens.
# ---------------------------------------------------------------------------
[CmdletBinding()]
param(
    [string] $Email = "organizer@eventticket.local",

    [int] $Minutes = 120
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$apiProject = Join-Path $repoRoot "src\EventTicket.API\EventTicket.API.csproj"

# --- secrets -------------------------------------------------------------------
$secretsJson = dotnet user-secrets --project $apiProject list --json
# The CLI wraps the JSON in marker lines; keep only what is between them.
$secretsJson = ($secretsJson | Where-Object { $_ -notmatch "//BEGIN|//END" }) -join "`n"
$secrets = $secretsJson | ConvertFrom-Json

$signingKey = $secrets."Jwt:Key"
if ([string]::IsNullOrWhiteSpace($signingKey)) {
    throw "Jwt:Key is not in user-secrets. Run tools\setup.ps1 again to generate one."
}

# --- the user ------------------------------------------------------------------
Push-Location $repoRoot
try {
    $row = docker compose exec -T postgres psql -U eventticket -d eventticket -t -A -F "|" `
        -c "SELECT id, name, role FROM users WHERE email = '$Email';"
}
finally {
    Pop-Location
}

$row = ($row | Where-Object { $_ -match "\|" } | Select-Object -First 1)
if ([string]::IsNullOrWhiteSpace($row)) {
    throw "No user with email $Email. Has the API run once to seed the database?"
}

$parts = $row.Trim().Split("|")
$userId = $parts[0]
$userName = $parts[1]
$userRole = $parts[2]

# --- the token -----------------------------------------------------------------
function ConvertTo-Base64Url([byte[]] $bytes) {
    [Convert]::ToBase64String($bytes).TrimEnd("=").Replace("+", "-").Replace("/", "_")
}

$issuedAt = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$expiresAt = [DateTimeOffset]::UtcNow.AddMinutes($Minutes).ToUnixTimeSeconds()

$header = @{ alg = "HS256"; typ = "JWT" } | ConvertTo-Json -Compress

# The claim names come from Application/Common/Security/JwtClaimNames.cs.
$payload = [ordered]@{
    sub   = $userId
    name  = $userName
    email = $Email
    role  = $userRole
    iss   = "EventTicket"
    aud   = "EventTicket.Client"
    iat   = $issuedAt
    exp   = $expiresAt
} | ConvertTo-Json -Compress

$encodedHeader = ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes($header))
$encodedPayload = ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes($payload))
$signingInput = "$encodedHeader.$encodedPayload"

$hmac = New-Object System.Security.Cryptography.HMACSHA256
$hmac.Key = [Text.Encoding]::UTF8.GetBytes($signingKey)
$signature = ConvertTo-Base64Url ($hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes($signingInput)))

Write-Host "user : $userName ($userRole)" -ForegroundColor Cyan
Write-Host "id   : $userId" -ForegroundColor Cyan
Write-Host "valid: $Minutes minutes" -ForegroundColor Cyan
Write-Host ""
Write-Output "$signingInput.$signature"
