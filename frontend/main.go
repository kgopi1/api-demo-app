package main

import (
	"bytes"
	"context"
	"encoding/json"
	"html/template"
	"io"
	"log"
	"net/http"
	"net/url"
	"os"
	"time"

	"github.com/prometheus/client_golang/prometheus"
	"github.com/prometheus/client_golang/prometheus/promhttp"
)

type Item struct {
	ID          string `json:"id"`
	Name        string `json:"name"`
	Description string `json:"description"`
	CreatedAt   string `json:"created_at"`
}

type PageData struct {
	Items   []Item
	Message string
	Error   string
}

var page = template.Must(template.ParseFiles("templates/index.html"))
var apiURL = env("API_BASE_URL", "http://api:5000")
var apiClient = &http.Client{Timeout: 5 * time.Second}
var requestCount = prometheus.NewCounterVec(prometheus.CounterOpts{
	Name: "frontend_http_requests_total", Help: "HTTP requests handled by the Go frontend.",
}, []string{"route", "method", "status"})
var requestDuration = prometheus.NewHistogramVec(prometheus.HistogramOpts{
	Name: "frontend_http_request_duration_seconds", Help: "Frontend HTTP request duration in seconds.",
	Buckets: prometheus.DefBuckets,
}, []string{"route", "method"})
var apiFailures = prometheus.NewCounter(prometheus.CounterOpts{
	Name: "frontend_api_failures_total", Help: "Failed calls from frontend to the API tier.",
})

func env(key, fallback string) string {
	if value := os.Getenv(key); value != "" {
		return value
	}
	return fallback
}

func instrument(route string, handler http.HandlerFunc) http.HandlerFunc {
	return func(w http.ResponseWriter, r *http.Request) {
		start := time.Now()
		recorder := &statusWriter{ResponseWriter: w, status: http.StatusOK}
		handler(recorder, r)
		requestCount.WithLabelValues(route, r.Method, http.StatusText(recorder.status)).Inc()
		requestDuration.WithLabelValues(route, r.Method).Observe(time.Since(start).Seconds())
	}
}

type statusWriter struct {
	http.ResponseWriter
	status int
}

func (w *statusWriter) WriteHeader(status int) {
	w.status = status
	w.ResponseWriter.WriteHeader(status)
}

func main() {
	prometheus.MustRegister(requestCount, requestDuration, apiFailures)
	mux := http.NewServeMux()
	mux.HandleFunc("GET /", instrument("home", home))
	mux.HandleFunc("POST /items", instrument("create_item", createItem))
	mux.HandleFunc("POST /items/delete", instrument("delete_item", deleteItem))
	mux.Handle("GET /metrics", promhttp.Handler())
	mux.HandleFunc("GET /healthz", func(w http.ResponseWriter, _ *http.Request) {
		w.WriteHeader(http.StatusOK)
		_, _ = w.Write([]byte("ok\n"))
	})

	server := &http.Server{Addr: ":8080", Handler: mux, ReadHeaderTimeout: 5 * time.Second}
	log.Printf("Go frontend listening on %s; API=%s", server.Addr, apiURL)
	log.Fatal(server.ListenAndServe())
}

func home(w http.ResponseWriter, r *http.Request) {
	data := PageData{Message: r.URL.Query().Get("message")}
	resp, err := apiClient.Get(apiURL + "/api/items")
	if err != nil {
		apiFailures.Inc()
		data.Error = "The API service is unavailable. Please try again."
	} else {
		defer resp.Body.Close()
		if resp.StatusCode != http.StatusOK {
			apiFailures.Inc()
			data.Error = "The API service could not load items."
		} else if err := json.NewDecoder(resp.Body).Decode(&data.Items); err != nil {
			apiFailures.Inc()
			data.Error = "The API returned an unreadable response."
		}
	}
	if err := page.Execute(w, data); err != nil {
		log.Printf("render page: %v", err)
	}
}

func createItem(w http.ResponseWriter, r *http.Request) {
	if err := r.ParseForm(); err != nil {
		http.Error(w, "invalid form", http.StatusBadRequest)
		return
	}
	body, _ := json.Marshal(map[string]string{
		"name": r.FormValue("name"), "description": r.FormValue("description"),
	})
	resp, err := apiRequest(r.Context(), http.MethodPost, "/api/items", body)
	if err != nil {
		apiFailures.Inc()
		http.Redirect(w, r, "/?message=Could+not+create+item", http.StatusSeeOther)
		return
	}
	defer resp.Body.Close()
	if resp.StatusCode < 200 || resp.StatusCode >= 300 {
		apiFailures.Inc()
		http.Redirect(w, r, "/?message=Item+could+not+be+created", http.StatusSeeOther)
		return
	}
	http.Redirect(w, r, "/?message=Item+created", http.StatusSeeOther)
}

func deleteItem(w http.ResponseWriter, r *http.Request) {
	if err := r.ParseForm(); err != nil {
		http.Error(w, "invalid form", http.StatusBadRequest)
		return
	}
	path := "/api/items/" + url.PathEscape(r.FormValue("id"))
	resp, err := apiRequest(r.Context(), http.MethodDelete, path, nil)
	if err != nil {
		apiFailures.Inc()
		http.Redirect(w, r, "/?message=Could+not+delete+item", http.StatusSeeOther)
		return
	}
	defer resp.Body.Close()
	if resp.StatusCode < 200 || resp.StatusCode >= 300 {
		apiFailures.Inc()
		http.Redirect(w, r, "/?message=Item+could+not+be+deleted", http.StatusSeeOther)
		return
	}
	http.Redirect(w, r, "/?message=Item+deleted", http.StatusSeeOther)
}

func apiRequest(ctx context.Context, method, path string, body []byte) (*http.Response, error) {
	var requestBody io.Reader
	if body != nil {
		requestBody = bytes.NewReader(body)
	}
	req, err := http.NewRequestWithContext(ctx, method, apiURL+path, requestBody)
	if err != nil {
		return nil, err
	}
	if body != nil {
		req.Header.Set("Content-Type", "application/json")
	}
	return apiClient.Do(req)
}
