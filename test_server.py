#!/usr/bin/env python3
"""
GoPos Settings — End-to-End Test Server
Mimics the GoPos API to test the initial-install flow without hitting production.

Setup:
    pip install flask

Run:
    python test_server.py              # default port 8080
    python test_server.py --port 9000

Then in GoPos.Settings:
    1. Unlock Developer mode  (5 clicks on version label → PIN: 5678)
    2. Developer → Network → set API Base URL to: http://localhost:8080/
    3. Click Save
    4. Go to Networking → enter any Device Token → click Retrieve Details
    5. Verify Device Config, Products & Carriers are populated from the data below
"""

import argparse
import base64
import json
import time
from datetime import datetime, timezone, timedelta

from flask import Flask, request, jsonify

app = Flask(__name__)

# ── ANSI colours for console output ───────────────────────────────────────────
GREEN  = "\033[92m"
YELLOW = "\033[93m"
CYAN   = "\033[96m"
RED    = "\033[91m"
DIM    = "\033[2m"
RESET  = "\033[0m"

# ── Hardcoded test data ────────────────────────────────────────────────────────

SETUP_RESPONSE = {
    "jwtToken":   None,          # populated at runtime via _make_jwt()
    "branchId":   "BR001",
    "branchName": "Test Branch — Downtown",
    "lanes": [
        "Lane 1",
        "Lane 2",
        "Lane 3",
    ],
    "usbIdentifiers": [
        {"deviceType": "CastleNo",   "vidPid": "USB\\VID_0CA6&PID_A050"},
        {"deviceType": "VerifoneNo", "vidPid": "USB\\VID_193A&PID_1000"},
    ],
    "carriers": [
        {"carrierId": 1, "carrierName": "Digicel"},
        {"carrierId": 2, "carrierName": "BMobile"},
    ],
    "products": [
        {"productId": 1223, "productName": "Digicel Top Up $100",  "carrierId": 1},
        {"productId": 1224, "productName": "Digicel Top Up $200",  "carrierId": 1},
        {"productId": 1225, "productName": "Digicel Top Up $500",  "carrierId": 1},
        {"productId": 1226, "productName": "BMobile Top Up $100",  "carrierId": 2},
        {"productId": 1227, "productName": "BMobile Top Up $200",  "carrierId": 2},
        {"productId": 1228, "productName": "BMobile Top Up $500",  "carrierId": 2},
    ],
}


def _make_jwt() -> str:
    """
    Build a minimal JWT readable by JwtSecurityTokenHandler.ReadJwtToken().
    ReadJwtToken() parses without signature validation — the fake sig is fine.
    """
    def b64url(obj: dict) -> str:
        raw = json.dumps(obj, separators=(",", ":")).encode()
        return base64.urlsafe_b64encode(raw).rstrip(b"=").decode()

    header = b64url({"alg": "HS256", "typ": "JWT"})
    payload = b64url({
        "terminal":     "TERM-TEST-001",
        "clerkId":      "CLERK-001",
        "goMerchantId": "MERCH-TEST-001",
        "jwtversion":   "2",
        "iat":          int(time.time()),
        "exp":          int((datetime.now(timezone.utc) + timedelta(days=365)).timestamp()),
    })
    # Fake signature — not validated by ReadJwtToken
    fake_sig = base64.urlsafe_b64encode(b"GoPosFakeTestSignature").rstrip(b"=").decode()
    return f"{header}.{payload}.{fake_sig}"


REGISTER_RESPONSE = {
    "status":     "authorized",
    "message":    "Device registered successfully (test server).",
    "jwtToken":   _make_jwt(),
    "expiryDate": (datetime.now(timezone.utc) + timedelta(days=365)).isoformat(),
}


# ── Request/response logging ───────────────────────────────────────────────────

def _log_request(route: str):
    body = request.get_json(silent=True) or {}
    ts   = datetime.now().strftime("%H:%M:%S")
    print(f"\n{CYAN}{'─'*64}{RESET}")
    print(f"{CYAN}  {ts}  {request.method} {route}{RESET}")

    # Print notable headers only
    for key in ("X-Device-Token", "X-Authorization", "Content-Type"):
        val = request.headers.get(key)
        if val:
            display = val[:60] + "…" if len(val) > 60 else val
            print(f"{DIM}  {key}: {display}{RESET}")

    if body:
        # Mask secrets in body output
        display_body = {
            k: ("***" if k.lower() in ("devicetoken", "jwttoken") else v)
            for k, v in body.items()
        }
        print(f"  Body: {json.dumps(display_body)}")


def _log_response(code: int, data: dict):
    colour = GREEN if code < 400 else RED
    print(f"{colour}  → {code}{RESET}")
    print(f"{DIM}  {json.dumps(data)[:120]}…{RESET}" if len(json.dumps(data)) > 120
          else f"{DIM}  {json.dumps(data)}{RESET}")


# ── Routes ─────────────────────────────────────────────────────────────────────

@app.post("/api/v2/DesktopTerminal/Setup")
def setup():
    _log_request("/api/v2/DesktopTerminal/Setup")

    body         = request.get_json(silent=True) or {}
    device_token = (
        body.get("deviceToken", "")
        or request.headers.get("X-Device-Token", "")
    ).strip()

    if not device_token:
        err = {"error": "deviceToken is required"}
        _log_response(400, err)
        return jsonify(err), 400

    resp = {**SETUP_RESPONSE, "jwtToken": _make_jwt()}
    print(f"{GREEN}  Device token accepted — returning hardcoded merchant configuration + JWT{RESET}")
    _log_response(200, resp)
    return jsonify(resp)


@app.post("/api/v2/DesktopTerminal/RegisterDevice")
def register_device():
    _log_request("/api/v2/DesktopTerminal/RegisterDevice")
    _log_response(200, REGISTER_RESPONSE)
    return jsonify(REGISTER_RESPONSE)


@app.post("/api/v2/PinVoucherSale/SMS/TopUp")
def topup():
    _log_request("/api/v2/PinVoucherSale/SMS/TopUp")
    body = request.get_json(silent=True) or {}
    resp = {
        "invoiceNo":           f"INV-TEST-{int(time.time())}",
        "pin":                 "1234-5678-9012-3456",
        "controlNo":           "CTRL-TEST-001",
        "responseCode":        "00",
        "responseMessage":     "Transaction successful (test server).",
        "isSystemError":       False,
        "transactionId":       f"TXN-{int(time.time())}",
        "transactionDateTime": datetime.now(timezone.utc).isoformat(),
    }
    _log_response(200, resp)
    return jsonify(resp)


@app.post("/api/v2/DesktopTerminal/Log")
def log_entry():
    _log_request("/api/v2/DesktopTerminal/Log")
    print(f"{DIM}  Log entry acknowledged{RESET}")
    return jsonify({"received": True})


@app.get("/api/v2/DesktopTerminal/CheckForUpdate")
def check_update():
    _log_request("/api/v2/DesktopTerminal/CheckForUpdate")
    resp = {
        "version":     "1.0.1",
        "downloadUrl": f"http://localhost:{_port}/downloads/GoPos-1.0.1.exe",
    }
    _log_response(200, resp)
    return jsonify(resp)


# Catch-all: log any unhandled route so you can see what the app is calling
@app.route("/<path:path>", methods=["GET", "POST", "PUT", "DELETE"])
def catch_all(path):
    _log_request(f"/{path}  [UNHANDLED]")
    err = {"error": f"Route /{path} is not implemented on the test server."}
    _log_response(404, err)
    return jsonify(err), 404


# ── Entry point ────────────────────────────────────────────────────────────────

_port = 8080

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="GoPos API mock server for Settings E2E testing")
    parser.add_argument("--port", type=int, default=8080, help="Port to listen on (default: 8080)")
    args   = parser.parse_args()
    _port  = args.port

    url = f"http://localhost:{_port}/"

    print(f"""
{CYAN}╔══════════════════════════════════════════════════════════╗
║         GoPos Settings — End-to-End Test Server          ║
╠══════════════════════════════════════════════════════════╣
║  Listening on: {url:<45}║
╚══════════════════════════════════════════════════════════╝{RESET}

{YELLOW}How to run the initial-install test:{RESET}

  1. Start GoPos.Settings
  2. Unlock Developer mode  {DIM}(5 clicks on version label → PIN: 5678){RESET}
  3. Developer → Network
       API Base URL  →  {GREEN}{url}{RESET}
       Timeout       →  30  (faster failures for testing)
       Click Save
  4. Navigate to Networking
       Enter any Device Token  →  e.g. device-token-abc
       Click Retrieve Details
  5. Check Device Config → Branch ID / Branch Name should be populated
     Check Products & Carriers → should show test data below

{YELLOW}Hardcoded data that will be returned:{RESET}
  Branch : BR001 — Test Branch — Downtown
  Lanes  : Lane 1, Lane 2, Lane 3
  USB    : CastleNo / VerifoneNo
  Carriers: Digicel (1), BMobile (2)
  Products: 6 top-up products across both carriers

{DIM}Waiting for requests…{RESET}
""")

    app.run(host="0.0.0.0", port=_port, debug=False)
