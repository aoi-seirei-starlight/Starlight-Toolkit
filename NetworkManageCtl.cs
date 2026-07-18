/***********************************
*    Description：基于Mirror网络库的网络连接管理器，支持服务器/客户端模式切换和断线自动重连
*    Mountpoint：挂载在场景中任意GameObject上，配置网络类型和重连参数
*    Date：2022.05
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using Mirror;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class NetworkManageCtl : MonoBehaviour
{
    public enum NetWorkType
    {
        Server,
        Client,
        ServerOnly
    }
    public NetWorkType netWorkType;
    public bool autoLinkNetwork;
    public string serverIp = "localhost";
    public float reconnectInterval;
    public Text promptText;

    private float nextReconnectTime;
    private bool promptTextHover;
    void Start()
    {
        if (autoLinkNetwork)
        {
            LinkNetwork();
        }
    }

    private void Update()
    {
        if (promptText == null)
        {
            promptText = GameObject.Find("NetworkReaylogd").GetComponent<Text>();
        }
        if (!NetworkServer.active && !NetworkClient.isConnected && reconnectInterval > 0)
        {
            if (nextReconnectTime <= Time.time)
            {
                nextReconnectTime = Time.time + reconnectInterval;
                LinkNetwork();
                promptTextHover = true;
            }
            promptText.gameObject.SetActive(promptTextHover);
            promptText.text = "连接中断,请联系工作人员," + (int)(nextReconnectTime - Time.time) + "秒后重连";
        }
        else
        {
            promptText.gameObject.SetActive(false);
        }
    }
    public void LinkNetwork()
    {
        LinkNetwork(netWorkType);
    }
    public void LinkNetwork(NetWorkType netWorkType)
    {
        switch (netWorkType)
        {
            case NetWorkType.Server:
                NetworkManager.singleton.StartHost();
                break;
            case NetWorkType.Client:
                NetworkManager.singleton.networkAddress = serverIp;
                NetworkManager.singleton.StartClient();
                break;
            case NetWorkType.ServerOnly:
                NetworkManager.singleton.StartServer();
                break;
            default:
                break;
        }
    }
    public void LinkNetworkOFF()
    {
        LinkNetworkOFF(netWorkType);
    }
    public void LinkNetworkOFF(NetWorkType netWorkType)
    {
        switch (netWorkType)
        {
            case NetWorkType.Server:
                NetworkManager.singleton.StopHost();
                break;
            case NetWorkType.Client:
                NetworkManager.singleton.StopClient();
                break;
            case NetWorkType.ServerOnly:
                NetworkManager.singleton.StopServer();
                break;
            default:
                break;
        }
        nextReconnectTime = Time.time + reconnectInterval;
        promptTextHover = false;
    }

}
