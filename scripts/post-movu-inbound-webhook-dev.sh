#!/usr/bin/env bash

set -euo pipefail

URL="https://api-dev.puratos.com/movu-inbound/Webhook"
ACCESS_KEY="REPLACE_WITH_MOVU_APIM_SUBSCRIPTION_KEY"
CORRELATION_ID="local-movu-webhook-001"

if [[ "$ACCESS_KEY" == "REPLACE_WITH_MOVU_APIM_SUBSCRIPTION_KEY" ]]; then
  echo "Set ACCESS_KEY in $(basename "$0") before running it."
  exit 1
fi

read -r -d '' BODY <<'JSON' || true
{
  "notifications": [
    {
      "notificationType": "OrderLineProcessed",
      "notificationId": "54eba6da-ed67-4e4f-8246-771e9ff5d629",
      "timeStamp": "2025-02-13T15:27:27.6776695Z",
      "contextType": "Order",
      "payload": {
        "id": "4500098765",
        "order": "O-1234",
        "handlingUnitId": "HU-20002"
      }
    }
  ]
}
JSON

curl --request POST \
  --url "$URL" \
  --header "Content-Type: application/json" \
  --header "Ocp-Apim-Subscription-Key: $ACCESS_KEY" \
  --header "x-correlation-id: $CORRELATION_ID" \
  --data "$BODY"
