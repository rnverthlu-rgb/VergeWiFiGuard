package main

import (
	"testing"
	"time"
)

func TestNetworks(t *testing.T) {
	for _, c := range []struct {
		ids  []string
		bad  bool
		want state
	}{
		{[]string{"Example"}, false, blocked}, {[]string{"Mobile"}, false, allowed}, {nil, false, unknown}, {[]string{""}, false, unknown}, {[]string{"home"}, true, unknown}, {[]string{"home", "Example"}, true, blocked}, {[]string{"第二网络"}, false, blocked}, {[]string{"Example_2"}, false, allowed},
	} {
		if (Config{"block", []string{"Example", "第二网络"}}).classify(c.ids, c.bad) != c.want {
			t.Error(c)
		}
	}
}
func TestSwitchResume(t *testing.T) {
	var p policy
	for _, c := range []struct {
		n    int
		s    state
		stop bool
	}{{0, allowed, true}, {1, allowed, true}, {3, allowed, false}, {4, blocked, true}, {5, allowed, true}, {6, unknown, true}, {7, allowed, true}, {9, allowed, true}, {10, allowed, false}, {100, allowed, true}} {
		if p.restrict(c.s, time.Unix(int64(c.n), 0)) != c.stop {
			t.Error(c)
		}
	}
}
func TestNames(t *testing.T) {
	for _, s := range []string{"CLASH-VERGE.EXE", "verge-mihomo.exe", "verge-mihomo-alpha.exe"} {
		if !target(s) {
			t.Fatal(s)
		}
	}
	for _, s := range []string{"mihomo.exe", "chrome.exe", "myclash-verge.exe", "clash-verge-service.exe"} {
		if target(s) {
			t.Fatal(s)
		}
	}
}
func TestPopup(t *testing.T) {
	var l limiter
	now := time.Now()
	if !l.notify(now, false) || l.notify(now, false) || !l.notify(now, true) || !l.notify(now.Add(time.Minute), false) {
		t.Fatal("popup")
	}
}
func TestConfig(t *testing.T) {
	for _, s := range []string{"", "{}", `{"mode":"allow","networks":[]}`, `{"mode":"block","networks":[" "]}`, `{"mode":"bad","networks":["A"]}`, `{"mode":"block","networks":["123456789012345678901234567890123"]}`} {
		if _, e := parse([]byte(s)); e == nil {
			t.Error(s)
		}
	}
	c, e := parse([]byte(`{"mode":"allow","networks":["A","房间 1"]}`))
	if e != nil || c.classify([]string{"A", "房间 1"}, false) != allowed || c.classify([]string{"A", "B"}, false) != blocked || c.classify([]string{"a"}, false) != blocked || c.classify(nil, false) != unknown {
		t.Fatal(c, e)
	}
}
