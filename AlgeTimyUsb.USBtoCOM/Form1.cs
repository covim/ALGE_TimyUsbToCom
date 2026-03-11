using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.IO.Ports;
using System.Threading;
using System.Threading.Tasks;

namespace AlgeTimyUsb.USBtoCOM
{
    public partial class Form1 : Form
    {

        Alge.TimyUsb timyUsb;
        private SerialPort serialPort;
        private readonly object serialPortLock = new object();
        private CancellationTokenSource formClosingCts;

        public Form1()
        {
            InitializeComponent();
            formClosingCts = new CancellationTokenSource();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            timyUsb = new Alge.TimyUsb(this);
            timyUsb.Start();
            btnStart.Enabled = false;
            btnStop.Enabled = true;

            timyUsb.DeviceConnected += new EventHandler<Alge.DeviceChangedEventArgs>(timyUsb_DeviceConnected);
            timyUsb.DeviceDisconnected += new EventHandler<Alge.DeviceChangedEventArgs>(timyUsb_DeviceDisconnected);
            timyUsb.LineReceived += new EventHandler<Alge.DataReceivedEventArgs>(timyUsb_LineReceived);
            timyUsb.PnPDeviceAttached += new EventHandler(timyUsb_PnPDeviceAttached);
            timyUsb.PnPDeviceDetached += new EventHandler(timyUsb_PnPDeviceDetached);

            AddLogLine("Process is " + (IntPtr.Size == 8 ? "x64" : "x86"));

            try
            {
                comboComPorts.Items.AddRange(SerialPort.GetPortNames());
                if (comboComPorts.Items.Count > 0)
                    comboComPorts.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                AddLogLine("COM port enumeration error: " + ex.Message);
            }
        }


        void timyUsb_PnPDeviceDetached(object sender, EventArgs e)
        {
            AddLogLine("Device detached");
        }

        void timyUsb_PnPDeviceAttached(object sender, EventArgs e)
        {
            AddLogLine("Device attached");
        }


        void timyUsb_LineReceived(object sender, Alge.DataReceivedEventArgs e)
        {
            if (e?.Data == null)
                return;

            AddLogLine(e.Data);

            if (e.Data.StartsWith("PROG: "))
            {
                try
                {
                    ProcessProgramResponse(e.Data);
                }
                catch (Exception ex)
                {
                    AddLogLine("Program response processing error: " + ex.Message);
                }
            }

            lock (serialPortLock)
            {
                if (serialPort != null && serialPort.IsOpen)
                {
                    try
                    {
                        Task.Run(() =>
                        {
                            try
                            {
                                lock (serialPortLock)
                                {
                                    if (serialPort != null && serialPort.IsOpen)
                                    {
                                        serialPort.WriteLine(e.Data);
                                        serialPort.BaseStream.Flush();
                                    }
                                }
                            }
                            catch (TimeoutException)
                            {
                                AddLogLine("COM-Port TimeOut");
                            }
                            catch (Exception ex)
                            {
                                AddLogLine("COM write error: " + ex.Message);
                            }
                        }, formClosingCts.Token);
                    }
                    catch (ObjectDisposedException)
                    {
                        AddLogLine("Cannot queue write - serial port was disposed");
                    }
                    catch (Exception ex)
                    {
                        AddLogLine("Failed to queue write to COM: " + ex.Message);
                    }
                }
            }
        }

        private void ProcessProgramResponse(string line)
        {
            if (line == null || line.Length < 6)
                return;

            string programString = line.Substring(6);
            AddLogLine("Active program: '" + programString + "'");
        }

        void timyUsb_DeviceDisconnected(object sender, Alge.DeviceChangedEventArgs e)
        {
            if (e?.Device == null || timyUsb == null)
                return;

            AddLogLine("Device " + e.Device.Id + " disconnected, " + timyUsb.ConnectedDevicesCount + " total connected");
        }

        void timyUsb_DeviceConnected(object sender, Alge.DeviceChangedEventArgs e)
        {
            if (e?.Device == null || timyUsb == null)
                return;

            AddLogLine("Device " + e.Device.Id + " connected, " + timyUsb.ConnectedDevicesCount + " total connected");
        }

        void AddLogLine(string str)
        {
            if (str == null)
                return;

            if (InvokeRequired)
            {
                try
                {
                    Invoke(new Action(() => { AddLogLine(str); }));
                }
                catch (ObjectDisposedException)
                {
                    // Form is closed, cannot log
                }
            }
            else
            {
                try
                {
                    listBox1.Items.Insert(0, str);
                }
                catch (ObjectDisposedException)
                {
                    // Form is closed
                }
            }
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (timyUsb != null)
            {
                timyUsb.DeviceConnected -= new EventHandler<Alge.DeviceChangedEventArgs>(timyUsb_DeviceConnected);
                timyUsb.DeviceDisconnected -= new EventHandler<Alge.DeviceChangedEventArgs>(timyUsb_DeviceDisconnected);
                timyUsb.LineReceived -= new EventHandler<Alge.DataReceivedEventArgs>(timyUsb_LineReceived);
                timyUsb.PnPDeviceAttached -= new EventHandler(timyUsb_PnPDeviceAttached);
                timyUsb.PnPDeviceDetached -= new EventHandler(timyUsb_PnPDeviceDetached);
            }

            if (formClosingCts != null)
            {
                try
                {
                    formClosingCts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // Already disposed
                }
            }

            lock (serialPortLock)
            {
                try
                {
                    if (serialPort != null)
                    {
                        try
                        {
                            if (serialPort.IsOpen)
                            {
                                serialPort.DataReceived -= new SerialDataReceivedEventHandler(SerialPort_DataReceived);
                                serialPort.Close();
                            }
                        }
                        finally
                        {
                            serialPort.Dispose();
                            serialPort = null;
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("Serial port cleanup error: " + ex.Message);
                }
            }

            if (formClosingCts != null)
            {
                try
                {
                    formClosingCts.Dispose();
                }
                catch (ObjectDisposedException)
                {
                    // Already disposed
                }
            }
        }



        private void button2_Click(object sender, EventArgs e)
        {
            timyUsb.Start();
            btnStart.Enabled = false;
            btnStop.Enabled = true;
        }

        private void button3_Click(object sender, EventArgs e)
        {
            timyUsb.Stop();
            btnStart.Enabled = true;
            btnStop.Enabled = false;
        }


        private void listBox1_DoubleClick(object sender, EventArgs e)
        {
            var str = listBox1.SelectedItem;
            if (str != null)
                Clipboard.SetText(str.ToString());
        }

        private void btnOpenCom_Click(object sender, EventArgs e)
        {
            if (comboComPorts.SelectedItem == null)
            {
                AddLogLine("No COM port selected");
                return;
            }

            lock (serialPortLock)
            {
                try
                {
                    if (serialPort != null && serialPort.IsOpen)
                    {
                        try
                        {
                            serialPort.DataReceived -= new SerialDataReceivedEventHandler(SerialPort_DataReceived);
                            serialPort.Close();
                        }
                        finally
                        {
                            serialPort.Dispose();
                            serialPort = null;
                        }

                        btnOpenCom.Text = "Open COM";
                        AddLogLine("COM closed");
                        return;
                    }

                    string portName = comboComPorts.SelectedItem.ToString();
                    serialPort = new SerialPort(portName, 9600, Parity.None, 8, StopBits.One);
                    serialPort.NewLine = "\r";
                    serialPort.WriteTimeout = 1000;
                    serialPort.ReadTimeout = 1000;
                    serialPort.DataReceived += new SerialDataReceivedEventHandler(SerialPort_DataReceived);
                    serialPort.Open();
                    btnOpenCom.Text = "Close COM";
                    AddLogLine("COM " + serialPort.PortName + " opened");
                }
                catch (Exception ex)
                {
                    AddLogLine("COM open error: " + ex.Message);
                    if (serialPort != null)
                    {
                        try
                        {
                            serialPort.Dispose();
                        }
                        catch { }
                        serialPort = null;
                    }
                }
            }
        }

        private void SerialPort_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            lock (serialPortLock)
            {
                try
                {
                    if (serialPort == null || !serialPort.IsOpen)
                        return;

                    string data = serialPort.ReadLine();
                    if (string.IsNullOrEmpty(data))
                        return;

                    AddLogLine("COM received: " + data);

                    if (timyUsb != null)
                    {
                        try
                        {
                            timyUsb.Send(data + "\r");
                            AddLogLine("Sent to USB: " + data);
                        }
                        catch (Exception ex)
                        {
                            AddLogLine("USB send error: " + ex.Message);
                        }
                    }
                }
                catch (TimeoutException)
                {
                    AddLogLine("COM read timeout");
                }
                catch (ObjectDisposedException)
                {
                    // Serial port was disposed
                }
                catch (Exception ex)
                {
                    AddLogLine("COM read error: " + ex.Message);
                }
            }
        }
    }
}
