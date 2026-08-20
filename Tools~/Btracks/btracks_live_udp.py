"""
BTrackS live CoP -> UDP sender.

Purpose
-------
Reads a BTrackS balance board through a PhidgetBridge 1046,
computes calibrated center-of-pressure (CoP), and streams
the live values to Unity over UDP.

No CSV logging.
No resampling.
No LabVIEW.

For a requested 50 Hz target on the older PhidgetBridge 1046,
20 ms is not a supported data interval. The program therefore
uses the next faster supported interval:

    16 ms = 62.5 Hz nominal native acquisition

Unity receives these genuine native samples with no interpolation.

UDP packet format
-----------------
FULL,cop_x_cm,cop_y_cm,FR,BR,BL,FL,weight_lbs

Example:
FULL,1.23450,-2.34560,35.1234,34.8211,33.2051,34.1102,137.2598

Coordinate convention
---------------------
X = mediolateral
    positive = right

Y = anteroposterior
    positive = forward / toward handle

CoP is transmitted in centimeters.
The Unity Postural Privacy package converts it to meters.
"""

from __future__ import annotations

import argparse
import socket
import sys
import time

from Phidget22.BridgeGain import BridgeGain
from Phidget22.Devices.VoltageRatioInput import VoltageRatioInput


# ============================================================
# BTRACKS CALIBRATION
# ============================================================

# Calibration slopes from the existing BTrackS scripts.
#
# IMPORTANT:
# We intentionally do NOT apply the original calibration
# intercept after taring.
#
# If:
#       Force = a*x + b
#
# and the empty-board reading is:
#       Force0 = a*x0 + b
#
# then:
#       Force - Force0 = a*(x - x0)
#
# Therefore the intercept cancels after an empty-board tare.

CAL_SLOPE = [
    99.7216,   # FR
    100.1399,  # BR
    102.3415,  # BL
    200.7457,  # FL
]


# ============================================================
# BOARD GEOMETRY
# ============================================================

BOARD_WIDTH_CM = 40.0
BOARD_LENGTH_CM = 60.0

HALF_WIDTH_CM = BOARD_WIDTH_CM / 2.0
HALF_LENGTH_CM = BOARD_LENGTH_CM / 2.0


# Channel order:
#
# 0 = Front Right
# 1 = Back Right
# 2 = Back Left
# 3 = Front Left

SENSOR_NAMES = [
    "FR",
    "BR",
    "BL",
    "FL",
]


SENSOR_X_CM = [
    +HALF_WIDTH_CM,   # FR
    +HALF_WIDTH_CM,   # BR
    -HALF_WIDTH_CM,   # BL
    -HALF_WIDTH_CM,   # FL
]


SENSOR_Y_CM = [
    +HALF_LENGTH_CM,  # FR
    -HALF_LENGTH_CM,  # BR
    -HALF_LENGTH_CM,  # BL
    +HALF_LENGTH_CM,  # FL
]


# Ignore CoP when almost no load is present.
MIN_FORCE_LBS = 5.0


# ============================================================
# ACQUISITION
# ============================================================

DEFAULT_TARGET_RATE_HZ = 50.0

# Older PhidgetBridge 1046 revisions use data intervals
# in 8 ms increments.
PHIDGET_INTERVAL_QUANTUM_MS = 8

DEFAULT_BASELINE_SECONDS = 2.0


# ============================================================
# UDP
# ============================================================

DEFAULT_UDP_HOST = "127.0.0.1"
DEFAULT_UDP_PORT = 5057


# ============================================================
# GLOBAL BASELINE
# ============================================================

baseline = [
    0.0,
    0.0,
    0.0,
    0.0,
]


# ============================================================
# CLEANUP
# ============================================================

def close_channels(
    channels: list[VoltageRatioInput]
) -> None:

    for channel in channels:

        try:
            channel.close()

        except Exception:
            pass


# ============================================================
# PHIDGET INTERVAL
# ============================================================

def choose_native_interval_ms(
    target_rate_hz: float
) -> int:
    """
    Choose the closest supported acquisition interval that is
    at least as fast as the requested target rate.

    Example:

        target = 50 Hz
        desired interval = 20 ms

    Supported older-1046 intervals:
        8, 16, 24, 32, ...

    Therefore:
        16 ms -> 62.5 Hz
    """

    if target_rate_hz <= 0:
        raise ValueError(
            "Target sampling rate must be greater than zero."
        )


    desired_interval_ms = (
        1000.0 /
        target_rate_hz
    )


    interval_ms = int(
        desired_interval_ms //
        PHIDGET_INTERVAL_QUANTUM_MS
    ) * PHIDGET_INTERVAL_QUANTUM_MS


    interval_ms = max(
        PHIDGET_INTERVAL_QUANTUM_MS,
        interval_ms
    )


    return interval_ms


# ============================================================
# OPEN BTRACKS
# ============================================================

def open_channels(
    target_rate_hz: float
) -> tuple[list[VoltageRatioInput], int]:

    requested_interval_ms = (
        choose_native_interval_ms(
            target_rate_hz
        )
    )


    channels: list[VoltageRatioInput] = []

    last_error: Exception | None = None


    for attempt in range(1, 4):

        try:

            channels = []


            # ------------------------------------------------
            # Open all four bridge channels
            # ------------------------------------------------

            for channel_index in range(4):

                channel = VoltageRatioInput()

                channel.setChannel(
                    channel_index
                )

                channel.openWaitForAttachment(
                    10_000
                )

                channels.append(
                    channel
                )


            # ------------------------------------------------
            # Configure channels
            # ------------------------------------------------

            for channel in channels:

                channel.setBridgeGain(
                    BridgeGain.BRIDGE_GAIN_128
                )

                channel.setDataInterval(
                    requested_interval_ms
                )


            time.sleep(
                0.5
            )


            last_error = None

            break


        except Exception as exc:

            last_error = exc


            print(
                f"Attach/configuration attempt "
                f"{attempt}/3 failed: {exc}"
            )


            close_channels(
                channels
            )


            channels = []


            time.sleep(
                1.0
            )


    if (
        last_error is not None
        or len(channels) != 4
    ):

        print()
        print(
            "Could not attach all four BTrackS channels."
        )

        print(
            "Check that:"
        )

        print(
            "  1. BTrackS Assess is closed"
        )

        print(
            "  2. LabVIEW is closed"
        )

        print(
            "  3. another Unity/Phidget script is not "
            "opening the board"
        )

        print(
            "  4. the USB cable is connected"
        )

        print(
            "  5. the Phidget22 driver is installed"
        )


        raise RuntimeError(
            f"Could not attach BTrackS: {last_error}"
        )


    # --------------------------------------------------------
    # Verify all channels use the same interval
    # --------------------------------------------------------

    actual_intervals = [
        int(
            channel.getDataInterval()
        )
        for channel in channels
    ]


    if len(
        set(actual_intervals)
    ) != 1:

        raise RuntimeError(
            "BTrackS channels have inconsistent "
            f"data intervals: {actual_intervals}"
        )


    actual_interval_ms = (
        actual_intervals[0]
    )


    native_rate_hz = (
        1000.0 /
        actual_interval_ms
    )


    serial_number = (
        channels[0]
        .getDeviceSerialNumber()
    )


    print()
    print(
        "BTrackS connected"
    )

    print(
        f"Serial number: {serial_number}"
    )

    print(
        "Channels: FR, BR, BL, FL"
    )

    print(
        "Bridge gain: 128"
    )

    print(
        f"Requested minimum rate: "
        f"{target_rate_hz:.2f} Hz"
    )

    print(
        f"Native acquisition interval: "
        f"{actual_interval_ms} ms"
    )

    print(
        f"Nominal native rate: "
        f"{native_rate_hz:.3f} Hz"
    )


    if abs(
        native_rate_hz -
        target_rate_hz
    ) > 0.01:

        print(
            "NOTE: Live data is NOT being resampled."
        )

        print(
            f"Unity will receive the native "
            f"{native_rate_hz:.3f} Hz stream."
        )


    return (
        channels,
        actual_interval_ms
    )


# ============================================================
# LOW-DRIFT WAIT
# ============================================================

def wait_until(
    deadline: float
) -> None:

    while True:

        remaining = (
            deadline -
            time.perf_counter()
        )


        if remaining <= 0:
            return


        if remaining > 0.002:

            time.sleep(
                remaining -
                0.001
            )


        # For the final ~1 ms we intentionally spin rather than
        # sleep to reduce Windows scheduling jitter.


# ============================================================
# BASELINE / TARE
# ============================================================

def capture_baseline(
    channels: list[VoltageRatioInput],
    native_rate_hz: float,
    seconds: float
) -> None:

    global baseline


    if seconds <= 0:

        raise ValueError(
            "Baseline duration must be greater than zero."
        )


    sample_count = max(
        1,
        round(
            native_rate_hz *
            seconds
        )
    )


    interval_seconds = (
        1.0 /
        native_rate_hz
    )


    sums = [
        0.0,
        0.0,
        0.0,
        0.0,
    ]


    print()
    print(
        "================================================"
    )

    print(
        "KEEP THE BTRACKS BOARD COMPLETELY EMPTY"
    )

    print(
        f"Capturing baseline for "
        f"{seconds:.1f} seconds..."
    )

    print(
        "================================================"
    )

    print()


    next_deadline = (
        time.perf_counter()
    )


    for _ in range(
        sample_count
    ):

        wait_until(
            next_deadline
        )


        readings = [
            channel.getVoltageRatio()
            for channel in channels
        ]


        for index, reading in enumerate(
            readings
        ):

            sums[index] += (
                reading
            )


        next_deadline += (
            interval_seconds
        )


    baseline = [
        value /
        sample_count

        for value in sums
    ]


    print(
        "Empty-board baseline:"
    )


    for name, value in zip(
        SENSOR_NAMES,
        baseline
    ):

        print(
            f"  {name}: {value:+.8f} V/V"
        )


    print()


# ============================================================
# READ + CALIBRATE
# ============================================================

def read_sensors(
    channels: list[VoltageRatioInput]
) -> tuple[
    list[float],
    list[float],
    float,
    float,
    float
]:

    # --------------------------------------------------------
    # Raw bridge voltage ratios
    # --------------------------------------------------------

    raw = [
        channel.getVoltageRatio()
        for channel in channels
    ]


    # --------------------------------------------------------
    # Convert tared bridge readings to force
    # --------------------------------------------------------

    forces: list[float] = []


    for index in range(4):

        # Phidget API returns V/V.
        #
        # Existing BTrackS calibration slopes were fitted
        # against mV/V.

        delta_mv_per_v = (
            (
                raw[index] -
                baseline[index]
            )
            *
            1000.0
        )


        force_lbs = (
            CAL_SLOPE[index]
            *
            delta_mv_per_v
        )


        # Negative force after tare is physically meaningless
        # for this use.

        force_lbs = max(
            force_lbs,
            0.0
        )


        forces.append(
            force_lbs
        )


    # --------------------------------------------------------
    # Total force
    # --------------------------------------------------------

    total_weight_lbs = sum(
        forces
    )


    # --------------------------------------------------------
    # No meaningful person on board
    # --------------------------------------------------------

    if (
        total_weight_lbs <
        MIN_FORCE_LBS
    ):

        return (
            raw,
            forces,
            0.0,
            0.0,
            total_weight_lbs
        )


    # --------------------------------------------------------
    # Center of pressure
    # --------------------------------------------------------

    cop_x_cm = (
        sum(
            forces[index]
            *
            SENSOR_X_CM[index]

            for index in range(4)
        )
        /
        total_weight_lbs
    )


    cop_y_cm = (
        sum(
            forces[index]
            *
            SENSOR_Y_CM[index]

            for index in range(4)
        )
        /
        total_weight_lbs
    )


    return (
        raw,
        forces,
        cop_x_cm,
        cop_y_cm,
        total_weight_lbs
    )


# ============================================================
# MAIN
# ============================================================

def main() -> None:

    parser = argparse.ArgumentParser(
        description=(
            "Live BTrackS CoP -> UDP sender "
            "for the Postural Privacy Unity package."
        )
    )


    parser.add_argument(
        "--target-rate",
        type=float,
        default=DEFAULT_TARGET_RATE_HZ,
        help=(
            "Desired minimum acquisition rate. "
            "The nearest supported native rate at or "
            "above this value is used."
        ),
    )


    parser.add_argument(
        "--baseline-seconds",
        type=float,
        default=DEFAULT_BASELINE_SECONDS,
        help="Duration of empty-board baseline.",
    )


    parser.add_argument(
        "--host",
        default=DEFAULT_UDP_HOST,
        help="Unity UDP receiver IP address.",
    )


    parser.add_argument(
        "--port",
        type=int,
        default=DEFAULT_UDP_PORT,
        help="Unity UDP receiver port.",
    )


    parser.add_argument(
        "--print-every",
        type=int,
        default=0,
        help=(
            "Print every N native samples. "
            "0 = approximately once per second."
        ),
    )


    args = parser.parse_args()


    print()
    print(
        "============================================"
    )

    print(
        " BTrackS Live CoP -> Unity UDP"
    )

    print(
        "============================================"
    )

    print()


    channels: list[VoltageRatioInput] = []

    udp_socket: socket.socket | None = None


    try:

        # ----------------------------------------------------
        # Open board
        # ----------------------------------------------------

        (
            channels,
            device_interval_ms,
        ) = open_channels(
            args.target_rate
        )


        native_rate_hz = (
            1000.0 /
            device_interval_ms
        )


        # ----------------------------------------------------
        # Empty-board tare
        # ----------------------------------------------------

        capture_baseline(
            channels,
            native_rate_hz,
            args.baseline_seconds
        )


        # ----------------------------------------------------
        # UDP
        # ----------------------------------------------------

        udp_socket = socket.socket(
            socket.AF_INET,
            socket.SOCK_DGRAM
        )


        udp_target = (
            args.host,
            args.port
        )


        print(
            "UDP output:"
        )

        print(
            f"  {udp_target[0]}:{udp_target[1]}"
        )

        print()


        print(
            "Packet format:"
        )

        print(
            "  FULL,cop_x_cm,cop_y_cm,"
            "FR,BR,BL,FL,weight_lbs"
        )

        print()


        print(
            "Ready."
        )

        print(
            "You can step onto the board now."
        )

        print()

        print(
            "Press Ctrl+C to stop."
        )

        print()


        # ----------------------------------------------------
        # Timing
        # ----------------------------------------------------

        interval_seconds = (
            device_interval_ms /
            1000.0
        )


        if args.print_every > 0:

            print_every = (
                args.print_every
            )

        else:

            print_every = max(
                1,
                round(
                    native_rate_hz
                )
            )


        session_start = (
            time.perf_counter()
        )


        next_deadline = (
            session_start
        )


        previous_sample_time: float | None = None


        sample_index = 0


        recent_dt_ms: list[float] = []


        # ====================================================
        # LIVE LOOP
        # ====================================================

        while True:

            wait_until(
                next_deadline
            )


            sample_time = (
                time.perf_counter()
            )


            (
                raw,
                forces,
                cop_x_cm,
                cop_y_cm,
                weight_lbs,
            ) = read_sensors(
                channels
            )


            # ------------------------------------------------
            # Send ONLY what the Unity BTrackS adapter expects
            # ------------------------------------------------

            message = (
                f"FULL,"
                f"{cop_x_cm:.5f},"
                f"{cop_y_cm:.5f},"
                f"{forces[0]:.4f},"
                f"{forces[1]:.4f},"
                f"{forces[2]:.4f},"
                f"{forces[3]:.4f},"
                f"{weight_lbs:.4f}\n"
            )


            try:

                udp_socket.sendto(
                    message.encode(
                        "utf-8"
                    ),
                    udp_target
                )


            except OSError as exc:

                print(
                    f"UDP warning: {exc}"
                )


            # ------------------------------------------------
            # Timing diagnostics
            # ------------------------------------------------

            sample_index += 1


            if previous_sample_time is not None:

                dt_ms = (
                    sample_time -
                    previous_sample_time
                ) * 1000.0


                recent_dt_ms.append(
                    dt_ms
                )


                # Keep memory bounded.

                if len(
                    recent_dt_ms
                ) > 1000:

                    recent_dt_ms = (
                        recent_dt_ms[-1000:]
                    )


            previous_sample_time = (
                sample_time
            )


            # ------------------------------------------------
            # Console status
            # ------------------------------------------------

            if (
                sample_index %
                print_every
                ==
                0
            ):

                runtime = (
                    sample_time -
                    session_start
                )


                achieved_rate = (
                    sample_index /
                    runtime
                    if runtime > 0
                    else 0.0
                )


                recent_values = (
                    recent_dt_ms[
                        -print_every:
                    ]
                )


                mean_dt_ms = (
                    sum(
                        recent_values
                    )
                    /
                    len(
                        recent_values
                    )

                    if recent_values
                    else 0.0
                )


                print(
                    f"#{sample_index:07d} | "
                    f"CoP X={cop_x_cm:+7.3f} cm | "
                    f"Y={cop_y_cm:+7.3f} cm | "
                    f"Weight={weight_lbs:6.2f} lb | "
                    f"Cells "
                    f"[FR={forces[0]:5.1f}, "
                    f"BR={forces[1]:5.1f}, "
                    f"BL={forces[2]:5.1f}, "
                    f"FL={forces[3]:5.1f}] | "
                    f"rate={achieved_rate:6.2f} Hz | "
                    f"mean dt={mean_dt_ms:6.3f} ms"
                )


            # ------------------------------------------------
            # Advance native acquisition schedule
            # ------------------------------------------------

            next_deadline += (
                interval_seconds
            )


            # ------------------------------------------------
            # If Windows delayed us badly, skip missed
            # deadlines instead of creating drift.
            # ------------------------------------------------

            now = (
                time.perf_counter()
            )


            if (
                now -
                next_deadline
                >
                interval_seconds
            ):

                missed = (
                    int(
                        (
                            now -
                            next_deadline
                        )
                        //
                        interval_seconds
                    )
                    +
                    1
                )


                next_deadline += (
                    missed *
                    interval_seconds
                )


    except KeyboardInterrupt:

        print()
        print(
            "Stopping BTrackS live sender..."
        )


    finally:

        if udp_socket is not None:

            udp_socket.close()


        close_channels(
            channels
        )


        print(
            "BTrackS closed cleanly."
        )


# ============================================================
# ENTRY POINT
# ============================================================

if __name__ == "__main__":

    try:

        main()


    except Exception as exc:

        print()
        print(
            f"ERROR: {exc}"
        )

        sys.exit(
            1
        )
