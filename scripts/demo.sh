#!/usr/bin/env bash
# End-to-end walkthrough of every user story against the running stack:
#   docker compose up -d --build && ./scripts/demo.sh
# Optional lock-expiry demo (start the stack with short locks first):
#   LOCK_DURATION=00:01:00 docker compose up -d && DEMO_EXPIRY=1 ./scripts/demo.sh
set -euo pipefail

GATEWAY="${GATEWAY:-http://localhost:8080}"

uuid() { od -An -N16 -tx1 /dev/urandom | tr -d ' \n' | sed -E 's/(.{8})(.{4})(.{4})(.{4})(.{12})/\1-\2-\3-\4-\5/'; }
field() { sed -E "s/.*\"$1\":(\"([^\"]*)\"|([^,}]*)).*/\2\3/"; } # value of a top-level string/number field
step() { printf '\n\033[1;36m== %s\033[0m\n' "$*"; }
check() { if eval "$2"; then printf '  \033[32m[OK]\033[0m %s\n' "$1"; else printf '  \033[31m[FAIL]\033[0m %s\n' "$1"; FAILED=1; fi; }
FAILED=0

# req METHOD PATH USER [JSON] -> sets STATUS and BODY, prints one line incl. the replica that served it
req() {
  local method=$1 path=$2 user=$3 body=${4:-} headers
  headers=$(mktemp)
  BODY=$(curl -s -X "$method" "$GATEWAY$path" -H "X-User-Id: $user" -H 'Content-Type: application/json' ${body:+--data "$body"} -D "$headers")
  STATUS=$(head -1 "$headers" | awk '{print $2}')
  local instance; instance=$(grep -i '^X-Instance:' "$headers" | tr -d '\r' | awk '{print $2}' || true)
  rm -f "$headers"
  printf '  %-6s %-75s -> %s  (instance %s)\n' "$method" "$path" "$STATUS" "${instance:--}"
}

show_cart() {
  req GET "/api/carts/$CART" "$ALICE"
  echo "$BODY" | grep -o '"name":"[^"]*","unitPrice":[0-9.]*' | sed -E 's/"name":"([^"]*)","unitPrice":(.*)/     - \1  \2/'
  echo "     total: $(echo "$BODY" | sed -E 's/.*"total":([0-9.]+).*/\1/')"
}

availability() { curl -s "$GATEWAY/api/products/$1" | field availability; }

step "Waiting for the gateway at $GATEWAY"
for _ in $(seq 1 60); do curl -sf "$GATEWAY/api/products" >/dev/null && break; sleep 2; done

mapfile -t P < <(curl -s "$GATEWAY/api/products" \
  | grep -o '"id":"[^"]*","name":"[^"]*","price":[0-9.]*,"availability":"Available"' | sed -E 's/"id":"([^"]*)".*/\1/' | head -8)
if (( ${#P[@]} < 8 )); then
  echo "Not enough available products left (demo checkouts sell them). Reset with: docker compose down -v && docker compose up -d"
  exit 1
fi
ALICE=$(uuid); BOB=$(uuid)
echo "Alice = $ALICE"
echo "Bob   = $BOB"

step "1. Alice creates a cart"
req POST /api/carts "$ALICE"
CART=$(echo "$BODY" | field cartId)
echo "  cartId = $CART"

step "2. Alice adds two products (each one gets locked for her cart)"
req POST "/api/carts/$CART/items" "$ALICE" "{\"productId\":\"${P[0]}\"}"
req POST "/api/carts/$CART/items" "$ALICE" "{\"productId\":\"${P[1]}\"}"
show_cart
check "product is locked" '[[ $(availability ${P[0]}) == Locked ]]'

step "3. Bob cannot take a product locked in Alice's cart"
req POST /api/carts "$BOB"
BOB_CART=$(echo "$BODY" | field cartId)
req POST "/api/carts/$BOB_CART/items" "$BOB" "{\"productId\":\"${P[0]}\"}"
echo "  $(echo "$BODY" | field detail)"
check "lock respected (409)" '[[ $STATUS == 409 ]]'

step "4. User isolation: Bob cannot read or change Alice's cart"
req GET "/api/carts/$CART" "$BOB"
check "Alice's cart is invisible to Bob (404)" '[[ $STATUS == 404 ]]'
req POST "/api/carts/$CART/items" "$BOB" "{\"productId\":\"${P[2]}\"}"
check "Bob cannot add to Alice's cart (404)" '[[ $STATUS == 404 ]]'

step "5. Alice uses several devices AT THE SAME TIME: 6 adds + 2 removes in parallel (spread over the replicas)"
for i in 2 3 4 5 6 7; do req POST "/api/carts/$CART/items" "$ALICE" "{\"productId\":\"${P[$i]}\"}" & done
for i in 0 1; do req DELETE "/api/carts/$CART/items/${P[$i]}" "$ALICE" & done
wait
show_cart
ITEMS=$(echo "$BODY" | grep -o '"productId"' | wc -l)
check "all 8 concurrent operations applied (6 items left)" '[[ $ITEMS == 6 ]]'
check "removed product's lock was released" '[[ $(availability ${P[0]}) == Available ]]'

step "6. Alice removes one more product"
req DELETE "/api/carts/$CART/items/${P[7]}" "$ALICE"
show_cart

step "7. Alice checks out -> an order request is generated"
req POST "/api/carts/$CART/checkout" "$ALICE"
ORDER=$(echo "$BODY" | field orderRequestId)
echo "  orderRequestId = $ORDER"
check "checkout accepted (202)" '[[ $STATUS == 202 ]]'
check "purchased products are sold" '[[ $(availability ${P[2]}) == Sold ]]'
req POST "/api/carts/$CART/items" "$ALICE" "{\"productId\":\"${P[7]}\"}"
check "checked-out cart is closed for changes (409)" '[[ $STATUS == 409 ]]'

step "8. The orders service picks the request up (RabbitMQ) and notifies Alice"
for _ in $(seq 1 20); do req GET "/api/orders/$ORDER" "$ALICE" >/dev/null; [[ $STATUS == 200 ]] && break; sleep 0.5; done
req GET "/api/orders/$ORDER" "$ALICE"
echo "  status: $(echo "$BODY" | field status), total: $(echo "$BODY" | sed -E 's/.*"total":([0-9.]+).*/\1/')"
req GET /api/notifications "$ALICE"
echo "  notification: $(echo "$BODY" | field message)"
check "user notified that fulfillment started" '[[ $BODY == *"is being processed"* ]]'

step "9. Internal product endpoints are not exposed by the gateway"
req PUT "/api/products/${P[7]}/locks/$BOB_CART" "$BOB"
check "lock endpoint blocked at the gateway (403)" '[[ $STATUS == 403 ]]'

if [[ "${DEMO_EXPIRY:-0}" == 1 ]]; then
  step "10. Lock expiry: Carol adds a product and walks away"
  CAROL=$(uuid)
  req POST /api/carts "$CAROL"; CAROL_CART=$(echo "$BODY" | field cartId)
  req POST "/api/carts/$CAROL_CART/items" "$CAROL" "{\"productId\":\"${P[7]}\"}"
  echo "  waiting ${EXPIRY_WAIT:-80}s (LOCK_DURATION + cleanup interval)..."
  sleep "${EXPIRY_WAIT:-80}"
  req GET "/api/carts/$CAROL_CART" "$CAROL"
  check "abandoned cart deleted (404)" '[[ $STATUS == 404 ]]'
  check "its product is free again" '[[ $(availability ${P[7]}) == Available ]]'
fi

echo
if (( FAILED )); then echo "Some checks FAILED"; exit 1; else echo "All checks passed."; fi
