# Orpuff Pro merchant setup

The packaged candidate uses -LicenseOnly with a public merchant file.
It can import production licenses offline and cannot open checkout.
The default Setup.exe without build arguments is a Free preview. Both payment and import buttons
are disabled until the app is built with a merchant URL and public key.
Pro adds the cloud's gaze, blink and group colors. Existing unsigned
2.0.6 installs already include the interactive cloud. Updating to Free
changes that behavior. Announce this before distributing the upgrade.

## Configure a private test deployment

1. Use a supported Node.js 24 runtime. Run `node payments/test.mjs` in the
   source directory. This uses a disposable key and loopback mock, with
   no Razorpay calls. The full Windows release suite runs it too.
2. Use a dedicated Razorpay test account or test-mode keys with automatic
   capture. Set up an HTTPS host dedicated to checkout. Reverse proxy
   /, /order, /recover and /confirm to 127.0.0.1 port 8080. Preserve Origin,
   limit POST bodies to 4 KiB and rate limit order creation and retries.
   Do not log cookies, callback bodies or license files.
3. Provision a persistent RSA private key (3072 bits recommended, exponent
   65537, PEM) in protected server storage. Keep an encrypted backup.
   Use completely separate signing keys and endpoints for test and live.
   Never put the private key, API secrets or merchant environment files in
   the repository, app or chat.
4. Set server environment variables ORPUFF_ORIGIN (HTTPS origin without
   trailing slash), RAZORPAY_KEY_ID, RAZORPAY_KEY_SECRET and
   ORPUFF_PRIVATE_KEY_FILE (absolute path to the protected PEM).
   Run `node payments/server.mjs` under a restricted service account.
5. Copy only the two public lines printed after “Public build settings”
   into a UTF-8 file outside the source tree. The first line is the HTTPS
   URL ending in / and the second is the base64 RSA modulus.
6. In a clean Windows source folder run
   ` .\Build-Release.ps1 -MerchantFile C:\Merchant\public.txt` then
   `.\Test-Release.ps1`. Use an isolated Windows test profile. Exercise
   Razorpay test checkout, cancellation, delayed capture, interrupted
   download, a repeat visit and a full offline restart after importing.
   The automated tests do not contact Razorpay or validate deployment.

## Payment and recovery

Checkout creates a server-side INR 4500 paise order. The browser has a
signed, HTTP-only order cookie for 24 hours. The normal callback requires
a valid payment signature and a captured payment fetched from Razorpay.
Recovery independently checks payments for that order using the server
API. The same captured order produces the same license. The API secret
also authenticates the cookie, so rotating it invalidates recovery sessions.

The buyer downloads OrpuffPro.orpuff and imports it through Settings or the
tray. The app saves the signed receipt in the current profile next to its
configuration and verifies it offline on startup. It has no expiry or
device binding. A copy can activate another PC. Refunds and chargebacks
cannot revoke an already issued offline license. Protect the backup.
Switching signing keys without supporting prior public keys will break
activation for prior buyers. Keep the same production signing key.

## Before taking money

Confirm merchant onboarding, support contact, recovery after cookie loss,
refund terms, customer disclosures, privacy and tax handling. Provide a
seller support process to reconcile receipts with Razorpay orders. The
sample service has no account database, email delivery, webhook processing
or automatic reconciliation. Test host availability and browser support
before distributing a live build. Windows code signing is separate from
license signing. No paid edition has been deployed or independently tested.

[Razorpay Standard Checkout](https://razorpay.com/docs/payments/payment-gateway/web-integration/standard/integration-steps/)
and [payment retrieval](https://razorpay.com/docs/api/payments/fetch-with-id/).
