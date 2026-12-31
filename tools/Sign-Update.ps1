# Use the Windows certificate store. Never write private key material to disk here.
param([string]$InputFile, [switch]$Initialize)
$ErrorActionPreference = 'Stop'
$keyPath = Join-Path $PSScriptRoot '../client/publisher.xml'
$subject = 'CN=Icebear UpdateInfo Publisher'
if ($Initialize) {
    if (Test-Path -LiteralPath $keyPath) { throw 'Publisher already pinned.' }
    $cert = New-SelfSignedCertificate -Type Custom -Subject $subject -CertStoreLocation Cert:\CurrentUser\My `
        -Provider 'Microsoft Software Key Storage Provider' -KeyAlgorithm RSA -KeyLength 3072 `
        -KeyUsage DigitalSignature -KeyExportPolicy Exportable -NotAfter (Get-Date).AddYears(10)
    [IO.File]::WriteAllText($keyPath, $cert.PublicKey.Key.ToXmlString($false), [Text.Encoding]::ASCII)
    return
}
$public = [IO.File]::ReadAllText($keyPath).Trim()
$store = [Security.Cryptography.X509Certificates.X509Store]::new('My', 'CurrentUser')
try {
    $store.Open('ReadOnly')
    $cert = $store.Certificates | Where-Object {
        $_.Subject -eq $subject -and $_.HasPrivateKey -and $_.PublicKey.Key.ToXmlString($false) -eq $public
    } | Select-Object -First 1
} finally {
    $store.Close()
}
if (!$cert) { throw 'Restore the Icebear UpdateInfo publisher certificate on this account before signing.' }
$rsa = [Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($cert)
try {
    $data = [IO.File]::ReadAllBytes($InputFile)
    $sha = [Security.Cryptography.HashAlgorithmName]::SHA256
    $padding = [Security.Cryptography.RSASignaturePadding]::Pkcs1
    $signature = $rsa.SignData($data, $sha, $padding)
    if (!$rsa.VerifyData($data, $signature, $sha, $padding)) { throw 'Signature verification failed.' }
    [Convert]::ToBase64String($signature)
} finally {
    $rsa.Dispose()
}
