<#
.SYNOPSIS
  Generates random 837P test files and uploads them to moto S3, or drops them in a folder.
.EXAMPLE
  .\Initialize-TestData.ps1 -Bucket my-bucket -Count 3
.EXAMPLE
  .\Initialize-TestData.ps1 -Bucket my-bucket -Count 0   # create buckets only
.EXAMPLE
  .\Initialize-TestData.ps1 -Directory C:\path\to\inbox
#>
param(
    [string]$Bucket,
    [string]$Directory,
    [string]$Endpoint = "http://127.0.0.1:5000",
    [ValidateRange(0, 100)][int]$Count = 1
)

$ErrorActionPreference = "Stop"

if (-not $Bucket -and -not $Directory) { throw "Specify -Bucket or -Directory." }

# Dummy credentials for moto. These stay set in the current terminal session.
$env:AWS_ACCESS_KEY_ID = "test"
$env:AWS_SECRET_ACCESS_KEY = "test"
$env:AWS_DEFAULT_REGION = "us-east-1"

function Get-Digits([int]$Length) {
    -join (1..$Length | ForEach-Object { Get-Random -Minimum 0 -Maximum 10 })
}

# 10-digit NPI with a valid check digit
function New-Npi {
    $base = "1" + (Get-Digits 8)
    $sum = 24
    for ($i = 0; $i -lt 9; $i++) {
        $d = [int]::Parse($base[$i].ToString())
        if ($i % 2 -eq 0) {
            $d *= 2
            if ($d -gt 9) { $d -= 9 }
        }
        $sum += $d
    }
    return $base + ((10 - ($sum % 10)) % 10)
}

function New-837P {
    $now = Get-Date
    $isaControl = Get-Digits 9
    $gsControl = Get-Random -Minimum 1 -Maximum 999999
    $stControl = Get-Digits 4
    $lastName = Get-Random -InputObject "HARPER", "NGUYEN", "OKAFOR", "SILVA", "KOWALSKI"
    $subscriber = Get-Random -InputObject "HANNA", "MARIA", "PRIYA", "ELENA"
    $patient = Get-Random -InputObject "GRACE", "LIAM", "NOAH", "AVA"

    $lines = @()
    $total = 0
    $lineCount = Get-Random -Minimum 1 -Maximum 5
    for ($n = 1; $n -le $lineCount; $n++) {
        $code = Get-Random -InputObject "99213", "99214", "87070", "86663"
        $charge = Get-Random -Minimum 10 -Maximum 250
        $date = $now.AddDays(-(Get-Random -Minimum 1 -Maximum 60)).ToString("yyyyMMdd")
        $total += $charge
        $lines += "LX*$n", "SV1*HC:$code*$charge*UN*1***1", "DTP*472*D8*$date"
    }

    # ST through the last service line
    $body = @(
        "ST*837*$stControl*005010X222A1"
        "BHT*0019*00*$(Get-Digits 6)*$($now.ToString('yyyyMMdd'))*$($now.ToString('HHmm'))*CH"
        "NM1*41*2*HARBOR CLAIMS SERVICES*****46*FWJ23"
        "PER*IC*VICTOR*TE*7205559163*EX*487"
        "NM1*40*2*SUMMIT CARE INSURANCE*****46*28652DKL"
        "HL*1**20*1"
        "PRV*BI*PXC*203BF0100Y"
        "NM1*85*2*PINECREST PHYSICIANS*****XX*$(New-Npi)"
        "N3*3100 COMMERCE PARKWAY"
        "N4*CLINTON*FL*33313"
        "REF*EI*$(Get-Digits 9)"
        "NM1*87*2*Silverlake Orthopedics"
        "N3*612 WESTGATE ROAD"
        "N4*CLINTON*FL*33313"
        "HL*2*1*22*1"
        "SBR*P**1813-QX******CI"
        "NM1*IL*1*$lastName*$subscriber****MI*TV$(Get-Digits 11)"
        "DMG*D8*19620501*F"
        "NM1*PR*2*SUMMIT CARE INSURANCE*****PI*810507456"
        "REF*G2*EP5548"
        "HL*3*2*23*0"
        "PAT*19"
        "NM1*QC*1*$lastName*$patient"
        "N3*58 MILLSTONE COURT"
        "N4*CLINTON*FL*33922"
        "DMG*D8*19920501*M"
        "CLM*$(Get-Digits 8)*$total***11:B:1*Y*A*Y*I"
        "REF*D9*$(Get-Digits 17)"
        "HI*BK:0340*BF:V7389"
    ) + $lines

    $segments = @(
        "ISA*00*          *00*          *ZZ*1234567        *ZZ*11111          *$($now.ToString('yyMMdd'))*$($now.ToString('HHmm'))*^*00501*$isaControl*1*T*:"
        "GS*HC*XXXXXXX*XXXXX*$($now.ToString('yyyyMMdd'))*$($now.ToString('HHmm'))*$gsControl*X*005010X222A1"
    ) + $body + @(
        "SE*$($body.Count + 1)*$stControl"   # count includes SE itself
        "GE*1*$gsControl"
        "IEA*1*$isaControl"
    )

    return ($segments -join "~`n") + "~"
}

# Create any missing buckets the app needs
if ($Bucket) {
    $existing = aws s3api list-buckets --query "Buckets[].Name" --output text --endpoint-url $Endpoint
    if ($LASTEXITCODE -ne 0) { throw "Could not reach S3 at $Endpoint. Is moto running?" }
    $existing = "$existing" -split "\s+"

    foreach ($required in $Bucket, "processed", "failed") {
        if ($existing -notcontains $required) {
            aws s3 mb "s3://$required" --endpoint-url $Endpoint
            if ($LASTEXITCODE -ne 0) { throw "Could not create bucket $required." }
        }
    }
}

if ($Directory) {
    $Directory = (Resolve-Path $Directory).Path
}

for ($i = 1; $i -le $Count; $i++) {
    $name = "test837P-$(Get-Date -Format 'yyyyMMddHHmmss')-$(Get-Digits 4).edi"
    $temp = Join-Path ([IO.Path]::GetTempPath()) "$name.tmp"
    [IO.File]::WriteAllText($temp, (New-837P))

    if ($Bucket) {
        aws s3 cp $temp "s3://$Bucket/$name" --endpoint-url $Endpoint
        if ($LASTEXITCODE -ne 0) { throw "Upload failed for $name." }
    }

    if ($Directory) {
        # Move only once fully written, so the app never sees a partial file
        Move-Item $temp (Join-Path $Directory $name)
        Write-Host "Created $name in $Directory"
    }
    else {
        Remove-Item $temp
    }
}
