package main

import (
	"strings"
	"time"
)

type state string

const (
	blocked state = "当前 Wi-Fi 受限制"
	unknown state = "无法确认 Wi-Fi，暂时保护"
	allowed state = "当前 Wi-Fi 允许使用"
)

func (c Config) classify(ssids []string, uncertain bool) state {
	for _, s := range ssids {
		if s != "" && c.denies(s) {
			return blocked
		}
		if s == "" {
			uncertain = true
		}
	}
	if uncertain || len(ssids) == 0 {
		return unknown
	}
	return allowed
}

type policy struct {
	since time.Time
	last  time.Time
}

func (p *policy) restrict(s state, t time.Time) bool {
	if s != allowed || t.Sub(p.last) > 2*time.Second || t.Before(p.last) {
		p.since = time.Time{}
	}
	p.last = t
	if s != allowed {
		return true
	}
	if p.since.IsZero() {
		p.since = t
	}
	return t.Sub(p.since) < 3*time.Second
}
func target(name string) bool {
	switch strings.ToLower(name) {
	case "clash-verge.exe", "clash verge.exe", "clash-verge-rev.exe", "verge-mihomo.exe", "verge-mihomo-alpha.exe", "verge-mihomo-beta.exe", "verge-mihomo-meta.exe", "verge-clash.exe":
		return true
	}
	return false
}

type limiter struct {
	last   time.Time
	failed bool
}

func (l *limiter) notify(now time.Time, failed bool) bool {
	if !l.last.IsZero() && now.Sub(l.last) < 30*time.Second && (!failed || l.failed) {
		return false
	}
	l.last = now
	l.failed = failed
	return true
}
