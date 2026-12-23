FROM golang:1.27-alpine AS build
WORKDIR /src
COPY go.mod ./
COPY main.go ./
RUN go mod tidy
COPY templates ./templates
RUN CGO_ENABLED=0 GOOS=linux go build -mod=readonly -trimpath -ldflags="-s -w" -o /out/frontend .

FROM alpine:3.22
RUN adduser -D -H -u 10001 appuser
WORKDIR /app
COPY --from=build /out/frontend ./frontend
COPY --from=build /src/templates ./templates
USER 10001:10001
EXPOSE 8080
ENTRYPOINT ["./frontend"]
