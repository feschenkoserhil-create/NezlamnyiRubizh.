FROM node:22-alpine
WORKDIR /app
COPY package.json ./
RUN npm install --omit=dev --no-audit --no-fund
COPY server ./server
ENV NODE_ENV=production
ENV PORT=7777
EXPOSE 7777
CMD ["node","server/server.js"]
