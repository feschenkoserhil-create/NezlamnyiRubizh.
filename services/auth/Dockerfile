FROM node:22-alpine
ENV NODE_ENV=production PORT=8080
WORKDIR /app
COPY server.mjs ./server.mjs
EXPOSE 8080/tcp
USER node
CMD ["node", "server.mjs"]
