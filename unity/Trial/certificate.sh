#!/usr/bin/env bash
# certificate.sh FOLDER: makes aes.pfx and 3des.pfx there, one certificate for localhost in two forms, for the server with TLS that is in the trial. The newest Unity refuses old forms of such a file, and old ones do not know the new form. Its key is made here, each time anew, and never in git.
set -euo pipefail
cd "$1"
openssl req -x509 -newkey rsa:2048 -nodes -days 3650 -subj /CN=localhost -addext "subjectAltName=IP:127.0.0.1,DNS:localhost" -keyout trial.key -out trial.pem 2> /dev/null
pack() { openssl pkcs12 -export -inkey trial.key -in trial.pem -passout pass:trial -out "$@"; }
pack aes.pfx -keypbe AES-256-CBC -certpbe AES-256-CBC -macalg sha256
pack 3des.pfx -keypbe PBE-SHA1-3DES -certpbe PBE-SHA1-3DES -macalg sha1
rm trial.key trial.pem
