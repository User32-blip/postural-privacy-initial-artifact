using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

using UnityEngine;


namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Receives live BTrackS CoP data from btracks_live_udp.py.
    ///
    /// Expected UDP packet:
    ///
    /// FULL,cop_x_cm,cop_y_cm,FR,BR,BL,FL,weight_lbs
    ///
    /// Only CoP X/Y are admitted into the postural-privacy
    /// telemetry path.
    ///
    /// Internal convention:
    /// X = mediolateral
    /// Y = anteroposterior
    /// units = meters
    /// </summary>
    public class BTrackSCopUdpSource : CopTelemetrySource
    {
        [Header("UDP")]

        [SerializeField]
        private int listenPort = 5057;


        [Header("Axis Options")]

        [SerializeField]
        private bool invertX = false;


        [SerializeField]
        private bool invertY = false;


        private UdpClient udpClient;

        private Thread receiverThread;

        private volatile bool running;


        private readonly ConcurrentQueue<CopTelemetrySample>
            pendingSamples =
                new ConcurrentQueue<CopTelemetrySample>();


        private Stopwatch stopwatch;


        public override string SourceName =>
            "BTrackS-UDP";


        // ==================================================
        // START
        // ==================================================

        private void Start()
        {
            stopwatch =
                Stopwatch.StartNew();


            try
            {
                udpClient =
                    new UdpClient(
                        listenPort
                    );


                udpClient.Client.ReceiveTimeout =
                    500;


                running =
                    true;


                receiverThread =
                    new Thread(
                        ReceiverLoop
                    );


                receiverThread.IsBackground =
                    true;


                receiverThread.Start();


                UnityEngine.Debug.Log(
                    "[PosturalPrivacy] BTrackS UDP ACTIVE | " +
                    $"Port={listenPort} | " +
                    "InputUnits=centimeters | " +
                    "InternalUnits=meters"
                );
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError(
                    "[PosturalPrivacy] BTrackS UDP failed to start: " +
                    ex.Message
                );


                enabled =
                    false;
            }
        }


        // ==================================================
        // BACKGROUND UDP RECEIVER
        // ==================================================

        private void ReceiverLoop()
        {
            IPEndPoint remote =
                new IPEndPoint(
                    IPAddress.Any,
                    0
                );


            while (running)
            {
                try
                {
                    byte[] bytes =
                        udpClient.Receive(
                            ref remote
                        );


                    string packet =
                        Encoding.UTF8
                            .GetString(bytes)
                            .Trim();


                    ParsePacket(
                        packet
                    );
                }
                catch (SocketException)
                {
                    // Receive timeout.
                    // This allows the loop to check whether
                    // Unity is shutting down.
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception)
                {
                    // Ignore one bad packet instead of
                    // terminating the receiver thread.
                }
            }
        }


        // ==================================================
        // PARSE BTRACKS PACKET
        // ==================================================

        private void ParsePacket(
            string packet)
        {
            if (
                string.IsNullOrWhiteSpace(
                    packet
                )
            )
            {
                return;
            }


            string[] parts =
                packet.Split(',');


            // Expected:
            //
            // 0 = FULL
            // 1 = cop_x_cm
            // 2 = cop_y_cm
            // 3 = FR
            // 4 = BR
            // 5 = BL
            // 6 = FL
            // 7 = weight_lbs

            if (parts.Length < 8)
            {
                return;
            }


            if (
                !string.Equals(
                    parts[0].Trim(),
                    "FULL",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return;
            }


            if (
                !float.TryParse(
                    parts[1],
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out float copXcm
                )
            )
            {
                return;
            }


            if (
                !float.TryParse(
                    parts[2],
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out float copYcm
                )
            )
            {
                return;
            }


            if (invertX)
            {
                copXcm =
                    -copXcm;
            }


            if (invertY)
            {
                copYcm =
                    -copYcm;
            }


            // Python sends centimeters.
            // The package stores meters.

            float copXmeters =
                copXcm *
                0.01f;


            float copYmeters =
                copYcm *
                0.01f;


            double timestamp =
                stopwatch.Elapsed.TotalSeconds;


            CopTelemetrySample sample =
                new CopTelemetrySample(
                    timestamp,
                    copXmeters,
                    copYmeters,
                    SourceName
                );


            pendingSamples.Enqueue(
                sample
            );
        }


        // ==================================================
        // UNITY MAIN THREAD
        // ==================================================

        private void Update()
        {
            while (
                pendingSamples.TryDequeue(
                    out CopTelemetrySample sample
                )
            )
            {
                PublishSample(
                    sample
                );
            }
        }


        // ==================================================
        // CLEANUP
        // ==================================================

        private void OnDestroy()
        {
            Shutdown();
        }


        private void OnApplicationQuit()
        {
            Shutdown();
        }


        private void Shutdown()
        {
            running =
                false;


            if (udpClient != null)
            {
                try
                {
                    udpClient.Close();
                }
                catch
                {
                }

                udpClient =
                    null;
            }


            if (
                receiverThread != null &&
                receiverThread.IsAlive
            )
            {
                receiverThread.Join(
                    1000
                );
            }


            receiverThread =
                null;


            if (stopwatch != null)
            {
                stopwatch.Stop();

                stopwatch =
                    null;
            }
        }
    }
}