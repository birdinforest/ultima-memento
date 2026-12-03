#!/usr/bin/env python3
"""Report a stalled Ultima Memento main loop without controlling the game process."""

import argparse
from collections import deque
from contextlib import closing
from datetime import datetime, timezone
from email.message import EmailMessage
from email.utils import formatdate
import os
from pathlib import Path
import re
import smtplib
import socket
import ssl
import time

HEARTBEAT = re.compile(r"[1-9][0-9]* [0-9a-f]{32} [1-9][0-9]*")
SMTP_RETRY_SECONDS = 60


def log(level, message):
    print(f"{datetime.now(timezone.utc).isoformat(timespec='seconds')} {level} {message}", flush=True)


def read_heartbeat(path):
    try:
        with path.open(encoding="ascii") as stream:
            value = stream.read(128).strip()
    except (OSError, UnicodeError):
        return None
    return value if HEARTBEAT.fullmatch(value) else None


def send_email(config, subject, body):
    host, port, mode, sender, recipient, user, password = config
    message = EmailMessage()
    message["Subject"] = subject
    message["From"] = sender
    message["To"] = recipient
    message["Date"] = formatdate(localtime=False)
    message.set_content(body)

    if mode == "ssl":
        client = smtplib.SMTP_SSL(host, port, timeout=10, context=ssl.create_default_context())
    else:
        client = smtplib.SMTP(host, port, timeout=10)
    with closing(client) as smtp:
        if mode == "starttls":
            smtp.starttls(context=ssl.create_default_context())
        if user:
            smtp.login(user, password)
        smtp.send_message(message)
    log("INFO", f"SMTP accepted {subject} for {recipient}")


def smtp_config():
    host = os.environ.get("UO_WATCHDOG_SMTP_HOST", "").strip()
    sender = os.environ.get("UO_WATCHDOG_SMTP_FROM", "").strip()
    recipient = os.environ.get("UO_WATCHDOG_SMTP_TO", "birdinforest@gmail.com").strip()
    mode = os.environ.get("UO_WATCHDOG_SMTP_MODE", "starttls").strip().lower()
    user = os.environ.get("UO_WATCHDOG_SMTP_USER", "")
    password = os.environ.get("UO_WATCHDOG_SMTP_PASSWORD", "")
    if not host or not sender or not recipient:
        raise ValueError("SMTP host, sender and recipient must be set")
    default_ports = {"starttls": "587", "ssl": "465", "local": "25"}
    if mode not in default_ports:
        raise ValueError("SMTP mode must be starttls, ssl or local")
    if bool(user) != bool(password):
        raise ValueError("set both SMTP user and password, or neither")
    if mode == "local" and (host not in ("localhost", "127.0.0.1", "::1") or user):
        raise ValueError("local SMTP requires a loopback address and no authentication")
    try:
        port = int(os.environ.get("UO_WATCHDOG_SMTP_PORT", default_ports[mode]))
    except ValueError as error:
        raise ValueError("SMTP port must be an integer from 1 to 65535") from error
    if not 0 < port < 65536:
        raise ValueError("SMTP port must be an integer from 1 to 65535")
    for address in (sender, recipient):
        if not re.fullmatch(r"[^\s,@<>]+@[^\s,@<>]+", address):
            raise ValueError("SMTP sender and recipient must each be a single email address")
    return host, port, mode, sender, recipient, user, password


def monitor(args, config, label):
    path = args.heartbeat
    last_value = read_heartbeat(path)
    last_progress = time.monotonic()
    ready = False
    alerted = False
    pending = deque()
    next_attempt = last_progress

    log("INFO", f"Monitoring {label} at {path}; timeout={args.timeout}s, startup grace={args.startup_grace}s")
    while True:
        value = read_heartbeat(path)
        now = time.monotonic()
        if value is not None and value != last_value:
            if alerted:
                log("INFO", f"{label} heartbeat recovered")
            elif not ready:
                log("INFO", f"{label} main loop heartbeat detected")
            ready = True
            alerted = False
            last_value = value
            last_progress = now

        limit = args.timeout if ready else args.startup_grace
        if not alerted and now - last_progress >= limit:
            details = "main loop heartbeat stopped advancing" if ready else "no advancing heartbeat during startup grace"
            last_pid = last_value.split()[0] if last_value else "unknown"
            body = f"{label}: {details} for {now - last_progress:.0f}s. Last PID: {last_pid}. Heartbeat: {path}"
            log("WARNING", body)
            if config is not None:
                pending.append(body)
            alerted = True

        if pending and now >= next_attempt:
            try:
                send_email(config, f"[Ultima Memento] Heartbeat timeout on {label}", pending[0])
            except (OSError, ValueError) as error:
                log("ERROR", f"SMTP alert failed ({type(error).__name__}); retrying in {SMTP_RETRY_SECONDS}s")
                next_attempt = time.monotonic() + SMTP_RETRY_SECONDS
            else:
                pending.popleft()
        time.sleep(args.poll_interval)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--heartbeat", type=Path, help="same file as UO_WATCHDOG_HEARTBEAT")
    parser.add_argument("--timeout", type=int, default=120, help="seconds without main loop progress (default: 120)")
    parser.add_argument("--startup-grace", type=int, default=300, help="seconds to wait for initial progress (default: 300)")
    parser.add_argument("--poll-interval", type=int, default=5, help="seconds between checks (default: 5)")
    parser.add_argument("--test-email", action="store_true", help="send a test message and exit")
    args = parser.parse_args()
    if not args.test_email and args.heartbeat is None:
        parser.error("--heartbeat is required in monitoring mode")
    if not 0 < args.poll_interval <= min(args.timeout, args.startup_grace):
        parser.error("poll interval must be positive and no greater than either timeout")
    try:
        config = smtp_config()
    except ValueError as error:
        if args.test_email:
            parser.error(str(error))
        config = None
        log("WARNING", f"Email alerts disabled; continuing with local alerts: {error}")
    label = socket.gethostname()
    try:
        if args.test_email:
            send_email(config, f"[Ultima Memento] Watchdog email test on {label}", "This is a watchdog mail delivery test.")
        else:
            monitor(args, config, label)
    except KeyboardInterrupt:
        return 0
    except (OSError, ValueError) as error:
        log("ERROR", f"Watchdog failed ({type(error).__name__})")
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
