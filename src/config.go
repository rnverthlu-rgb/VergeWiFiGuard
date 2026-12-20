package main

import (
	"encoding/json"
	"errors"
	"strings"
	"unicode/utf8"
)

type Config struct {
	Mode     string   `json:"mode"`
	Networks []string `json:"networks"`
}

func parse(data []byte) (Config, error) {
	var c Config
	bad := errors.New("invalid network configuration")
	if !utf8.Valid(data) || json.Unmarshal(data, &c) != nil || (c.Mode != "allow" && c.Mode != "block") || len(c.Networks) == 0 {
		return Config{}, bad
	}
	for _, n := range c.Networks {
		if strings.TrimSpace(n) == "" || len(n) > 32 || strings.ContainsAny(n, "\r\n\x00") {
			return Config{}, bad
		}
	}
	return c, nil
}
func (c Config) denies(ssid string) bool {
	for _, n := range c.Networks {
		if ssid == n {
			return c.Mode == "block"
		}
	}
	return c.Mode == "allow"
}
