package main

import (
	"context"
	"errors"
	"fmt"
	"os"
	"os/exec"
	"path/filepath"
	"strings"
	"sync"
	"syscall"
	"time"
	"unsafe"
)

var wlan = syscall.NewLazyDLL("wlanapi.dll")
var kernel = syscall.NewLazyDLL("kernel32.dll")

func ptr(v *uint16) uintptr { return uintptr(unsafe.Pointer(v)) }
func str(s string) *uint16  { return syscall.StringToUTF16Ptr(s) }
func message(s string) {
	syscall.NewLazyDLL("user32.dll").NewProc("MessageBoxW").Call(0, uintptr(unsafe.Pointer(str(s))), uintptr(unsafe.Pointer(str("Verge Wi-Fi Guard"))), 0x40030)
}

type adapter struct {
	ID          syscall.GUID
	Description [256]uint16
	State       uint32
}
type connection struct {
	State, Mode uint32
	Profile     [256]uint16
	Length      uint32
	SSID        [32]byte
}

func release(p unsafe.Pointer) { wlan.NewProc("WlanFreeMemory").Call(uintptr(p)) }
func network(cfg Config) state {
	var h uintptr
	var v uint32
	r, _, _ := wlan.NewProc("WlanOpenHandle").Call(2, 0, uintptr(unsafe.Pointer(&v)), uintptr(unsafe.Pointer(&h)))
	if r != 0 {
		return unknown
	}
	defer wlan.NewProc("WlanCloseHandle").Call(h, 0)
	var list unsafe.Pointer
	r, _, _ = wlan.NewProc("WlanEnumInterfaces").Call(h, 0, uintptr(unsafe.Pointer(&list)))
	if r != 0 || list == nil {
		return unknown
	}
	defer release(list)
	n := *(*uint32)(list)
	if n > 128 {
		return unknown
	}
	var ids []string
	bad := false
	for i := uint32(0); i < n; i++ {
		a := (*adapter)(unsafe.Add(list, 8+uintptr(i)*unsafe.Sizeof(adapter{})))
		if a.State == 4 {
			continue
		}
		if a.State != 1 {
			bad = true
			continue
		}
		var size uint32
		var c *connection
		r, _, _ = wlan.NewProc("WlanQueryInterface").Call(h, uintptr(unsafe.Pointer(&a.ID)), 7, 0, uintptr(unsafe.Pointer(&size)), uintptr(unsafe.Pointer(&c)), 0)
		if r != 0 || c == nil {
			bad = true
			continue
		}
		if size < uint32(unsafe.Sizeof(connection{})) || c.State != 1 || c.Length > 32 {
			bad = true
		} else {
			ids = append(ids, string(c.SSID[:c.Length]))
		}
		release(unsafe.Pointer(c))
	}
	return cfg.classify(ids, bad)
}
func stop(pid uint32) error {
	h, e := syscall.OpenProcess(0x101001, false, pid)
	if e != nil {
		if e == syscall.Errno(87) {
			return nil
		}
		return e
	}
	defer syscall.CloseHandle(h)
	var buf [32768]uint16
	n := uint32(len(buf))
	ok, _, e := kernel.NewProc("QueryFullProcessImageNameW").Call(uintptr(h), 0, uintptr(unsafe.Pointer(&buf[0])), uintptr(unsafe.Pointer(&n)))
	if ok == 0 {
		return e
	}
	if !target(filepath.Base(syscall.UTF16ToString(buf[:n]))) {
		return nil
	}
	if e = syscall.TerminateProcess(h, 1); e != nil {
		return e
	}
	if w, _ := syscall.WaitForSingleObject(h, 500); w != 0 {
		return errors.New("未确认退出")
	}
	return nil
}
func enforce() (found, failed bool) {
	h, e := syscall.CreateToolhelp32Snapshot(2, 0)
	if e != nil {
		return false, true
	}
	defer syscall.CloseHandle(h)
	var p syscall.ProcessEntry32
	p.Size = uint32(unsafe.Sizeof(p))
	for e = syscall.Process32First(h, &p); e == nil; e = syscall.Process32Next(h, &p) {
		if target(syscall.UTF16ToString(p.ExeFile[:])) {
			found = true
			if stop(p.ProcessID) != nil {
				failed = true
			}
		}
	}
	return found, failed || e != syscall.ERROR_NO_MORE_FILES
}

var dir string
var mu sync.Mutex

func logline(s string) {
	mu.Lock()
	defer mu.Unlock()
	path := filepath.Join(dir, "guard.log")
	if f, e := os.Stat(path); e == nil && f.Size() > 512000 {
		os.Remove(path + ".old")
		os.Rename(path, path+".old")
	}
	f, e := os.OpenFile(path, os.O_CREATE|os.O_WRONLY|os.O_APPEND, 0600)
	if e == nil {
		fmt.Fprintln(f, time.Now().Format("2006-01-02 15:04:05"), s)
		f.Close()
	}
}
func firewall(block bool) bool {
	mode := "no"
	if block {
		mode = "yes"
	}
	ctx, cancel := context.WithTimeout(context.Background(), 5*time.Second)
	defer cancel()
	c := exec.CommandContext(ctx, filepath.Join(os.Getenv("SystemRoot"), "System32", "netsh.exe"), "advfirewall", "firewall", "set", "rule", "name=VergeWiFiGuard-Verge-v1", "new", "enable="+mode)
	c.SysProcAttr = &syscall.SysProcAttr{HideWindow: true}
	return c.Run() == nil
}
func readable() string {
	if network(Config{}) == allowed {
		return "可读取当前连接"
	}
	return "无法确认 Wi-Fi"
}
func main() {
	if len(os.Args) > 1 && os.Args[1] == "check" {
		message("只读检测（仅检查 Wi-Fi 可读性，不评估名单）：" + readable() + "。\n未启动 Clash，也未切换网络。")
		return
	}
	exe, _ := os.Executable()
	dir = filepath.Dir(exe)
	if !strings.EqualFold(dir, filepath.Join(os.Getenv("ProgramFiles"), "VergeWiFiGuard")) {
		message("请从解压后的文件夹运行 Install.cmd。")
		return
	}
	h, _, e := kernel.NewProc("CreateMutexW").Call(0, 0, uintptr(unsafe.Pointer(str("Local\\VergeWiFiGuard-v1"))))
	if h == 0 || e == syscall.ERROR_ALREADY_EXISTS {
		return
	}
	defer syscall.CloseHandle(syscall.Handle(h))
	var p policy
	var l limiter
	var previous string
	updates := make(chan bool, 1)
	go func() {
		var warned bool
		for block := range updates {
			ok := firewall(block)
			logline(fmt.Sprintf("防火墙限制=%t 命令成功=%t", block, ok))
			if !ok && !warned {
				go message("防火墙规则更新失败，保护不完整。请先关闭 Clash，检查防火墙和安装状态。")
			}
			warned = !ok
		}
	}()
	var next time.Time
	var wanted bool
	for {
		s := unknown
		data, err := os.ReadFile(filepath.Join(dir, "networks.json"))
		if err == nil {
			if cfg, e := parse(data); e == nil {
				s = network(cfg)
			}
		}
		now := time.Now()
		b := p.restrict(s, now)
		status := fmt.Sprintf("%s | 限制=%t", s, b)
		if status != previous {
			logline(status)
			previous = status
		}
		if b {
			found, fail := enforce()
			if (found || fail) && l.notify(time.Now(), fail) {
				msg := "已结束检测到的 Clash Verge 进程。若网页打不开，请检查系统代理。"
				if fail {
					msg = "未能确认全部进程已退出。请立即手动关闭 Clash 并检查后台核心。"
				}
				msg = string(s) + "\n" + msg + "\n请在允许的 Wi-Fi 稳定连接后再打开。"
				logline(msg)
				go message(msg)
			}
		}
		if now.After(next) || wanted != b {
			select {
			case <-updates:
			default:
			}
			updates <- b
			wanted = b
			next = now.Add(30 * time.Second)
		}
		time.Sleep(400 * time.Millisecond)
	}
}
